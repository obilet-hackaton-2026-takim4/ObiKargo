using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Domain.Insurance;
using ObiKargo.Api.Domain.Pricing;
using ObiKargo.Api.Features.Search;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Features.Orders;

/// <inheritdoc />
public sealed class OrderBookingService(
    AppDbContext db,
    IOptions<CapacityOptions> capacityOptions,
    TimeProvider clock,
    ISearchCache searchCache,
    IEmailSender emailSender,
    ILogger<OrderBookingService> logger) : IOrderBookingService
{
    /// <summary>The first try plus one retry after a <c>TripSegment.RowVersion</c> conflict.</summary>
    private const int MaxAttempts = 2;

    private const string Currency = "TRY";

    public async Task<BookingResult> BookAsync(BookingRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Kg < 0m || request.Desi < 0m || (request.Kg == 0m && request.Desi == 0m))
        {
            throw new ArgumentException("Kg and desi must not be negative and at least one must be greater than zero.", nameof(request));
        }

        // The SQL Server provider retries on transient failures, which only works with user transactions when the
        // whole unit of work runs inside the execution strategy.
        var strategy = db.Database.CreateExecutionStrategy();
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var result = await strategy.ExecuteAsync(token => TryBookAsync(request, token), ct);
            if (result is not null)
            {
                if (result.Succeeded)
                {
                    // Outside the execution strategy and after the commit, so a retried attempt never sends twice.
                    searchCache.InvalidateTrip(request.TripId);
                    if (!request.IsSimulated)
                    {
                        await SendConfirmationAsync(result.Confirmation!.OrderId, request.ReceiverEmail, ct);
                    }
                }

                return result;
            }

            logger.LogInformation(
                "Segment load of trip {TripId} changed while booking (attempt {Attempt} of {MaxAttempts}).",
                request.TripId, attempt, MaxAttempts);
        }

        return BookingResult.Failure(BookingError.NoCapacity);
    }

    /// <summary>
    /// The order is already committed: a failing e-mail is logged and never undoes it. The receiver gets a copy of
    /// their own when <paramref name="receiverEmail"/> is set and differs from the sender's address; the address is not
    /// stored on the order. Each copy is tried on its own, so one rejected address does not swallow the other.
    /// </summary>
    private async Task SendConfirmationAsync(int orderId, string? receiverEmail, CancellationToken ct)
    {
        Order order;
        try
        {
            order = await db.Orders
                .AsNoTracking()
                .AsSplitQuery()
                .Include(o => o.Customer)
                .Include(o => o.Company)
                .Include(o => o.Cargo)
                .Include(o => o.FromStop).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
                .Include(o => o.ToStop).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
                .SingleAsync(o => o.Id == orderId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Confirmation e-mail for order {OrderId} could not be sent.", orderId);
            return;
        }

        await TryDeliverAsync(order, OrderConfirmationEmail.Build(order), ct);

        // One message when both give the same address: the sender's copy already says everything.
        var receiver = receiverEmail?.Trim();
        if (!string.IsNullOrEmpty(receiver) && !string.Equals(receiver, order.Customer.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await TryDeliverAsync(order, OrderConfirmationEmail.BuildReceiverCopy(order, receiver), ct);
        }
    }

    /// <summary>Sends one copy. A failure is only logged.</summary>
    private async Task TryDeliverAsync(Order order, EmailMessage message, CancellationToken ct)
    {
        try
        {
            await emailSender.SendAsync(message, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Confirmation e-mail for order {OrderId} could not be sent.", order.Id);
        }
    }

    /// <summary>One attempt in its own transaction. Returns null on a concurrency conflict (nothing was written).</summary>
    private async Task<BookingResult?> TryBookAsync(BookingRequest request, CancellationToken ct)
    {
        // A previous attempt (or a transient-failure retry of the strategy) may have left tracked entities behind.
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var now = clock.GetUtcNow().UtcDateTime;

        var trip = await db.Trips
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            // Two collections (stops, segments): one joined query would multiply their rows.
            .AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == request.TripId, ct);
        if (trip is null)
        {
            return BookingResult.Failure(BookingError.TripNotFound);
        }

        var journey = TripJourney.Create(trip, request.FromStopId, request.ToStopId);
        if (journey is null)
        {
            return BookingResult.Failure(BookingError.InvalidStops);
        }

        if (trip.Status != TripStatus.Scheduled || journey.From.DepartureAt is not { } boardingAt || boardingAt <= now)
        {
            return BookingResult.Failure(BookingError.TripNotBookable);
        }

        // The search hides trips of an inactive company or bus; a booking by id has to refuse them as well.
        if (!trip.Bus.IsActive || !await db.Companies.AsNoTracking().AnyAsync(c => c.Id == trip.CompanyId && c.IsActive, ct))
        {
            return BookingResult.Failure(BookingError.TripNotBookable);
        }

        var tariff = await db.Tariffs
            .AsNoTracking()
            .Where(t => t.CompanyId == trip.CompanyId && t.IsActive && t.ValidFrom <= now)
            .OrderByDescending(t => t.ValidFrom)
            .ThenByDescending(t => t.Id)
            .FirstOrDefaultAsync(ct);
        if (tariff is null)
        {
            logger.LogWarning("Company {CompanyId} has no active tariff; trip {TripId} cannot be booked.", trip.CompanyId, trip.Id);
            return BookingResult.Failure(BookingError.TripNotBookable);
        }

        if (!journey.FreeCapacity(capacityOptions.Value).CanFit(request.Kg, request.Desi))
        {
            return BookingResult.Failure(BookingError.NoCapacity);
        }

        // The segments are tracked, so SaveChanges checks their RowVersion: a concurrent booking or the simulation job
        // changing the same rows makes this attempt fail with DbUpdateConcurrencyException instead of overbooking.
        foreach (var segment in journey.Segments)
        {
            segment.CargoKg += request.Kg;
            segment.CargoDesi += request.Desi;
        }

        var rates = new TariffRates(tariff.BaseFee, tariff.PricePerUnit, tariff.PricePerUnitKm);
        var distanceKm = journey.DistanceKm;
        var price = PriceCalculator.Calculate(rates, request.Kg, request.Desi, distanceKm);
        var insurance = request.Insurance ?? [];
        var insuranceFee = InsuranceCatalog.TotalFee(insurance);
        // DeclaredPrice stays the cargo price, so the measurement settles the cargo only; the fixed insurance fee
        // is part of the total and of the card charge.
        var total = price + insuranceFee;
        var trackingNumber = await TrackingNumberGenerator.GenerateAsync(db, now, ct);

        var order = new Order
        {
            TrackingNumber = trackingNumber,
            Customer = new Customer
            {
                FullName = request.SenderFullName,
                Phone = request.SenderPhone,
                Email = request.SenderEmail,
                CreatedAt = now,
            },
            CompanyId = trip.CompanyId,
            TripId = trip.Id,
            FromStopId = journey.From.Id,
            ToStopId = journey.To.Id,
            Status = OrderStatus.Paid,
            ReceiverFullName = request.ReceiverFullName,
            ReceiverPhone = request.ReceiverPhone,
            DeclaredPrice = price,
            TotalPrice = total,
            TariffBaseFee = rates.BaseFee,
            TariffPricePerUnit = rates.PricePerUnit,
            TariffPricePerUnitKm = rates.PricePerUnitKm,
            DistanceKm = distanceKm,
            KvkkAcceptedAt = now,
            TermsAcceptedAt = now,
            ExtrasJson = OrderExtras.Serialize(insurance),
            IsSimulated = request.IsSimulated,
            CreatedAt = now,
            Cargo = new Cargo
            {
                DeclaredKg = request.Kg,
                DeclaredDesi = request.Desi,
                Description = request.Description,
            },
            Payments =
            [
                new Payment
                {
                    Type = PaymentType.Charge,
                    Status = PaymentStatus.Succeeded,
                    Amount = total,
                    CardLast4 = request.CardLast4,
                    CreatedAt = now,
                },
            ],
            Events =
            [
                new ShipmentEvent
                {
                    Type = ShipmentEventType.OrderCreated,
                    StationId = null,
                    OccurredAt = now,
                    Note = "Ödeme alındı.",
                },
            ],
        };
        db.Orders.Add(order);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return null;
        }
        // Two bookings picked the same tracking number at the same instant: the unique index on Order.TrackingNumber
        // rejected the second insert. Handled like the conflict above, so the retry picks a new number.
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return null;
        }

        logger.LogInformation(
            "Order {OrderId} ({TrackingNumber}) booked on trip {TripId}: {Kg} kg, {Desi} desi, {Price} {Currency} (insurance {InsuranceFee}), simulated={IsSimulated}.",
            order.Id, trackingNumber, trip.Id, request.Kg, request.Desi, total, Currency, insuranceFee, request.IsSimulated);

        return BookingResult.Success(new OrderConfirmation(
            order.Id, trackingNumber, total, Currency, nameof(OrderStatus.Paid), price, insuranceFee, insurance));
    }

    /// <summary>
    /// True when the database rejected the write because of a unique index: SQL Server errors 2601 and 2627, SQLite
    /// error 19. Deadlocks, lost connections and foreign key problems are not caught by it.
    /// </summary>
    internal static bool IsUniqueViolation(DbUpdateException exception)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (inner is SqlException { Number: 2601 or 2627 })
            {
                return true;
            }

            // Only the tests run on SQLite, so this project does not reference that provider: read the code by name.
            var type = inner.GetType();
            if (type.FullName == "Microsoft.Data.Sqlite.SqliteException"
                && type.GetProperty("SqliteErrorCode")?.GetValue(inner) is int errorCode
                && errorCode == 19)
            {
                return true;
            }
        }

        return false;
    }
}
