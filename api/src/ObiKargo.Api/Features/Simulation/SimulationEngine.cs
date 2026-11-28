using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Features.Simulation;

/// <summary>
/// One tick of the dummy world (A4). <see cref="SimulationService"/> calls <see cref="RunTickAsync"/> on a timer in a
/// fresh scope; tests call it directly with a fake clock. Every step is isolated: a failing step is logged and the
/// next one still runs, and anything it left in the change tracker is dropped.
/// </summary>
/// <remarks>
/// Shipment events are written with the stop times of the trip, never with "now", so a job that catches up after
/// downtime produces exactly the events (and times) it would have produced running continuously.
/// </remarks>
public sealed class SimulationEngine(
    AppDbContext db,
    DbSeeder seeder,
    IOrderBookingService booking,
    IReservationService reservations,
    TimeProvider clock,
    IOptions<SimulationOptions> simulationOptions,
    IOptions<CapacityOptions> capacityOptions,
    ISearchCache searchCache,
    ILogger<SimulationEngine> logger)
{
    /// <summary>Seats are sold on trips departing within this window.</summary>
    public static readonly TimeSpan SeatSalesWindow = TimeSpan.FromHours(72);

    /// <summary>Simulated orders are booked on trips departing in this window from now.</summary>
    public static readonly TimeSpan OrderWindowStart = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan OrderWindowEnd = TimeSpan.FromHours(48);

    /// <summary>
    /// The first order of each tick goes to a trip leaving within this window when there is one, so a freshly started
    /// demo shows parcels on the road within minutes instead of hours.
    /// </summary>
    public static readonly TimeSpan SoonWindowEnd = TimeSpan.FromHours(3);

    /// <summary>Simulated senders bring their parcel to the counter this long before the boarding stop departs.</summary>
    public static readonly TimeSpan AutoAcceptLead = TimeSpan.FromMinutes(90);
    public static readonly TimeSpan AcceptedBeforeDeparture = TimeSpan.FromMinutes(45);

    /// <summary>Parcels are loaded this long before the bus leaves the boarding stop.</summary>
    public static readonly TimeSpan LoadedBeforeDeparture = TimeSpan.FromMinutes(10);

    /// <summary>Simulated receivers pick up at least this long after arrival (plus a per-order spread).</summary>
    public static readonly TimeSpan PickupDelay = TimeSpan.FromHours(2);

    /// <summary>Orders on trips older than this are left alone, so every query stays inside a bounded window.</summary>
    private static readonly TimeSpan Lookback = TimeSpan.FromDays(14);

    private readonly Random _random = Random.Shared;

    public async Task RunTickAsync(CancellationToken ct = default)
    {
        await RunStepAsync("trip horizon", EnsureTripHorizonAsync, ct);
        await RunStepAsync("seat sales", SellSeatsAsync, ct);
        await RunStepAsync("simulated orders", CreateSimulatedOrdersAsync, ct);
        await RunStepAsync("auto-accept", AutoAcceptSimulatedOrdersAsync, ct);
        await RunStepAsync("trip progress", ProgressTripsAsync, ct);
        await RunStepAsync("deliveries", DeliverSimulatedOrdersAsync, ct);
    }

    private async Task RunStepAsync(string name, Func<CancellationToken, Task> step, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        db.ChangeTracker.Clear();
        try
        {
            await step(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // One broken step must not stop the others or the job; the next tick retries.
            logger.LogError(ex, "Simulation step '{Step}' failed", name);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---- Random trip heartbeat (own interval, called by the service on top of the tick) ------------------------------

    /// <summary>Creates one trip on a randomly chosen route, company and day (the 5-minute demo heartbeat).</summary>
    public async Task CreateRandomTripAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        db.ChangeTracker.Clear();

        var now = Now;
        var companies = await db.Companies
            .AsNoTracking()
            .Include(c => c.Buses).ThenInclude(b => b.BusModel)
            .Where(c => c.IsActive)
            .ToListAsync(ct);
        var candidates = companies.Where(c => c.Buses.Any(b => b.IsActive)).ToList();

        if (candidates.Count == 0)
        {
            logger.LogDebug("Random trip skipped: no active company with an active bus");
            return;
        }

        var company = candidates[_random.Next(candidates.Count)];
        var buses = company.Buses.Where(b => b.IsActive).ToList();
        var bus = buses[_random.Next(buses.Count)];
        var route = SeedCatalog.Routes[_random.Next(SeedCatalog.Routes.Count)];
        var reversed = _random.Next(2) == 1;

        var stationIds = await seeder.LoadStationIdsAsync(ct);
        var trip = TripFactory.Create(
            company.Id,
            bus,
            route,
            reversed,
            RandomDeparture(now),
            stationIds,
            capacityOptions.Value,
            _random,
            now);
        db.Trips.Add(trip);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Random trip created on route {RouteKey} for company {CompanyId}, departing {Departure:O}",
            route.Key,
            company.Id,
            trip.DepartureAt);
    }

    /// <summary>
    /// A departure at least two hours from now on a random day within the trip horizon; today uses the time
    /// left in the Turkish day, and if that no longer fits, a random slot tomorrow.
    /// </summary>
    private DateTime RandomDeparture(DateTime now)
    {
        var today = IstanbulTime.LocalDate(now);
        var dayOffset = _random.Next(SeedCatalog.TripHorizonDays);
        if (dayOffset > 0)
        {
            return IstanbulTime.ToUtc(today.AddDays(dayOffset), RandomSlot());
        }

        var earliest = now.AddHours(2);
        var (_, dayEnd) = IstanbulTime.DayRangeUtc(today);
        if (earliest >= dayEnd)
        {
            return IstanbulTime.ToUtc(today.AddDays(1), RandomSlot());
        }

        var secondsLeft = (int)(dayEnd - earliest).TotalSeconds;
        return earliest.AddSeconds(_random.Next(secondsLeft + 1));
    }

    private TimeOnly RandomSlot() => SeedCatalog.DepartureSlots[_random.Next(SeedCatalog.DepartureSlots.Count)];

    // ---- 1. Trip horizon --------------------------------------------------------------------------------------------

    private async Task EnsureTripHorizonAsync(CancellationToken ct)
    {
        var added = await seeder.EnsureTripsAsync(ct);
        if (added > 0)
        {
            logger.LogInformation("Simulation added {Count} trips to keep the horizon full", added);
        }
    }

    // ---- 2. Seat sales ----------------------------------------------------------------------------------------------

    private async Task SellSeatsAsync(CancellationToken ct)
    {
        var now = Now;
        var until = now + SeatSalesWindow;
        var capacity = capacityOptions.Value;

        var trips = await db.Trips
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > now && t.DepartureAt <= until)
            .ToListAsync(ct);

        var sold = 0;
        foreach (var trip in trips)
        {
            var model = trip.Bus.BusModel;
            var targetSeats = TargetSeats(trip, model.SeatCount, now);
            var tripSold = 0;

            foreach (var segment in trip.Segments)
            {
                if (segment.SoldSeats >= targetSeats)
                {
                    continue;
                }

                var wanted = Math.Min(_random.Next(0, 3), targetSeats - segment.SoldSeats);
                for (var i = 0; i < wanted && CanSellOneSeat(segment, model, capacity); i++)
                {
                    segment.SoldSeats++;
                    tripSold++;
                }
            }

            if (tripSold == 0)
            {
                continue;
            }

            try
            {
                await db.SaveChangesAsync(ct);
                sold += tripSold;
                // Search results are cached for a few seconds with the segment loads they were built with.
                searchCache.InvalidateTrip(trip.Id);
            }
            catch (DbUpdateConcurrencyException)
            {
                // The booking flow changed a segment of this trip meanwhile. Drop our change and try again next tick.
                // Only this trip's segments are pending (we save per trip), so detaching them leaves the others intact.
                foreach (var entry in db.ChangeTracker.Entries<TripSegment>().Where(e => e.State == EntityState.Modified).ToList())
                {
                    entry.State = EntityState.Detached;
                }

                logger.LogDebug("Seat sales skipped trip {TripId} after a concurrent segment update", trip.Id);
            }
        }

        if (sold > 0)
        {
            logger.LogDebug("Simulation sold {Seats} seats on {Trips} upcoming trips", sold, trips.Count);
        }
    }

    /// <summary>
    /// Occupancy grows as departure approaches: from 60% of the trip's final level 72 hours out to the full level at
    /// departure. The final level (65%..97%) is fixed per trip, so the target never jumps between ticks.
    /// </summary>
    private static int TargetSeats(Trip trip, int seatCount, DateTime now)
    {
        var finalOccupancy = 0.65 + new Random(trip.Id).NextDouble() * 0.32;
        var hoursLeft = Math.Clamp((trip.DepartureAt - now).TotalHours, 0, SeatSalesWindow.TotalHours);
        var occupancy = finalOccupancy * (1 - 0.4 * hoursLeft / SeatSalesWindow.TotalHours);
        return Math.Min(seatCount, (int)Math.Round(seatCount * occupancy));
    }

    /// <summary>One more seat fits when the bus has a free seat and the hold still has room for one passenger's luggage.</summary>
    private static bool CanSellOneSeat(TripSegment segment, BusModel model, CapacityOptions capacity)
    {
        if (segment.SoldSeats >= model.SeatCount)
        {
            return false;
        }

        var free = CapacityCalculator.FreeOnSegment(
            model.LuggageCapacityKg,
            model.LuggageCapacityDesi,
            new SegmentLoad(segment.SoldSeats, segment.CargoKg, segment.CargoDesi),
            capacity);
        return free.CanFit(capacity.PassengerLuggageKg, capacity.PassengerLuggageDesi);
    }

    // ---- 3. Simulated orders ----------------------------------------------------------------------------------------

    private async Task CreateSimulatedOrdersAsync(CancellationToken ct)
    {
        var count = simulationOptions.Value.OrdersPerTick;
        if (count <= 0)
        {
            return;
        }

        var now = Now;
        var from = now + OrderWindowStart;
        var until = now + OrderWindowEnd;

        var candidates = await db.Trips.AsNoTracking()
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt >= from && t.DepartureAt <= until)
            .Select(t => new { t.Id, t.DepartureAt, StopIds = t.Stops.OrderBy(s => s.Sequence).Select(s => s.Id).ToList() })
            .ToListAsync(ct);
        candidates.RemoveAll(c => c.StopIds.Count < 2);
        if (candidates.Count == 0)
        {
            return;
        }

        var soon = candidates.Where(c => c.DepartureAt <= now + SoonWindowEnd).ToList();

        var booked = 0;
        for (var i = 0; i < count; i++)
        {
            var pool = i == 0 && soon.Count > 0 ? soon : candidates;
            var trip = pool[_random.Next(pool.Count)];
            var fromIndex = _random.Next(0, trip.StopIds.Count - 1);
            var toIndex = _random.Next(fromIndex + 1, trip.StopIds.Count);

            var request = FakeCustomers.Booking(trip.Id, trip.StopIds[fromIndex], trip.StopIds[toIndex], _random);
            var result = await booking.BookAsync(request, ct);
            db.ChangeTracker.Clear();

            if (result.Succeeded)
            {
                booked++;
            }
            else
            {
                // No capacity left or the trip left meanwhile: normal for a simulated customer.
                logger.LogDebug("Simulated order on trip {TripId} not booked: {Error}", trip.Id, result.Error);
            }
        }

        if (booked > 0)
        {
            logger.LogInformation("Simulation booked {Count} simulated orders", booked);
        }
    }

    // ---- 4. Auto-accept simulated orders ----------------------------------------------------------------------------

    private async Task AutoAcceptSimulatedOrdersAsync(CancellationToken ct)
    {
        var now = Now;
        var limit = now + AutoAcceptLead;
        var oldest = now - Lookback;

        var orderIds = await db.Orders.AsNoTracking()
            .Where(o => o.IsSimulated
                && o.Status == OrderStatus.Paid
                && o.Trip.Status != TripStatus.Cancelled
                && o.FromStop.DepartureAt <= limit
                && o.FromStop.DepartureAt >= oldest)
            .Select(o => o.Id)
            .ToListAsync(ct);

        foreach (var orderId in orderIds)
        {
            try
            {
                await AcceptAsync(orderId, now, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Simulation could not auto-accept order {OrderId}", orderId);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>The simulated sender brings the parcel to the counter; the measurement matches the declaration.</summary>
    private async Task AcceptAsync(int orderId, DateTime now, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var order = await db.Orders
                .Include(o => o.Cargo)
                .Include(o => o.FromStop)
                .SingleAsync(o => o.Id == orderId, ct);
            if (order.Status != OrderStatus.Paid)
            {
                return;
            }

            // Never before the order itself: a parcel booked less than 45 min before departure is accepted on booking.
            var acceptedAt = Max(order.CreatedAt, Min(now, order.FromStop.DepartureAt!.Value - AcceptedBeforeDeparture));
            await reservations.ApplyMeasurementAsync(order.Id, order.Cargo.DeclaredKg, order.Cargo.DeclaredDesi, ct);

            order.Cargo.MeasuredAt = acceptedAt;
            order.Cargo.PriceDifference = 0m;
            order.Status = OrderStatus.Accepted;
            db.ShipmentEvents.Add(new ShipmentEvent
            {
                OrderId = order.Id,
                Type = ShipmentEventType.AcceptedAtStation,
                StationId = order.FromStop.StationId,
                OccurredAt = acceptedAt,
                Note = "Kargo gişede teslim alındı, ölçüm beyanla aynı.",
            });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    // ---- 5. Trip progress by the clock ------------------------------------------------------------------------------

    private async Task ProgressTripsAsync(CancellationToken ct)
    {
        var now = Now;

        var departed = await db.Trips
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Status, TripStatus.Departed), ct);
        var completed = await db.Trips
            .Where(t => t.Status == TripStatus.Departed && t.ArrivalAt <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Status, TripStatus.Completed), ct);
        if (departed + completed > 0)
        {
            logger.LogInformation("Simulation moved {Departed} trips to Departed and {Completed} to Completed", departed, completed);
        }

        // Orders, not trips, drive the events: this also catches orders that lag behind their trip (accepted late, or
        // the job was down). Accepted/InTransit orders are few, and the time window keeps the query bounded.
        var firstDue = now + LoadedBeforeDeparture;
        var oldest = now - Lookback;
        var orderIds = await db.Orders.AsNoTracking()
            .Where(o => (o.Status == OrderStatus.Accepted || o.Status == OrderStatus.InTransit)
                && o.Trip.Status != TripStatus.Cancelled
                && o.FromStop.DepartureAt <= firstDue
                && o.FromStop.DepartureAt >= oldest)
            .Select(o => o.Id)
            .ToListAsync(ct);

        foreach (var orderId in orderIds)
        {
            try
            {
                await AdvanceOrderAsync(orderId, now, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Simulation could not advance order {OrderId}", orderId);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task AdvanceOrderAsync(int orderId, DateTime now, CancellationToken ct)
    {
        var order = await db.Orders
            .Include(o => o.Events)
            .Include(o => o.FromStop)
            .Include(o => o.ToStop)
            .Include(o => o.Trip).ThenInclude(t => t.Stops)
            .SingleAsync(o => o.Id == orderId, ct);
        if (order.Status is not (OrderStatus.Accepted or OrderStatus.InTransit))
        {
            return;
        }

        var added = 0;
        foreach (var due in ScheduledEvents(order).Where(e => e.OccurredAt <= now))
        {
            if (order.Events.Any(e => e.Type == due.Type && e.StationId == due.StationId))
            {
                continue;
            }

            order.Events.Add(new ShipmentEvent
            {
                OrderId = order.Id,
                Type = due.Type,
                StationId = due.StationId,
                OccurredAt = due.OccurredAt,
                Note = due.Note,
            });
            added++;
        }

        var status = order.Status;
        if (order.Events.Any(e => e.Type == ShipmentEventType.ReadyForPickup))
        {
            status = OrderStatus.ReadyForPickup;
        }
        else if (order.Events.Any(e => e.Type == ShipmentEventType.DepartedStop))
        {
            status = OrderStatus.InTransit;
        }

        if (added == 0 && status == order.Status)
        {
            return;
        }

        order.Status = status;
        await db.SaveChangesAsync(ct);
    }

    private sealed record DueEvent(ShipmentEventType Type, int StationId, DateTime OccurredAt, string? Note);

    /// <summary>
    /// The events an order on the bus gets, each at the trip's stop time: loaded and departed at its boarding stop,
    /// arrived at every intermediate stop, and arrived plus ready for pickup at its drop-off stop.
    /// </summary>
    private static IEnumerable<DueEvent> ScheduledEvents(Order order)
    {
        var from = order.FromStop;
        var to = order.ToStop;
        var departure = from.DepartureAt!.Value;

        // Loaded shortly before departure, but never before the parcel was accepted (staff may accept at the last minute).
        var acceptedAt = order.Events
            .Where(e => e.Type == ShipmentEventType.AcceptedAtStation)
            .Select(e => (DateTime?)e.OccurredAt)
            .Min();
        var loadedAt = departure - LoadedBeforeDeparture;
        if (acceptedAt is { } accepted && accepted > loadedAt)
        {
            loadedAt = Min(accepted, departure);
        }

        yield return new DueEvent(ShipmentEventType.LoadedOnBus, from.StationId, loadedAt, null);
        yield return new DueEvent(ShipmentEventType.DepartedStop, from.StationId, departure, null);

        foreach (var stop in order.Trip.Stops.Where(s => s.Sequence > from.Sequence && s.Sequence < to.Sequence).OrderBy(s => s.Sequence))
        {
            yield return new DueEvent(ShipmentEventType.ArrivedAtStop, stop.StationId, stop.ArrivalAt!.Value, "Ara durağa ulaştı.");
        }

        var arrival = to.ArrivalAt!.Value;
        yield return new DueEvent(ShipmentEventType.ArrivedAtStop, to.StationId, arrival, null);
        yield return new DueEvent(ShipmentEventType.ReadyForPickup, to.StationId, arrival, "Alıcı kimliğiyle istasyondan teslim alabilir.");
    }

    // ---- 6. Simulated deliveries ------------------------------------------------------------------------------------

    private async Task DeliverSimulatedOrdersAsync(CancellationToken ct)
    {
        var now = Now;
        var arrivedBefore = now - PickupDelay;
        var oldest = now - Lookback;

        var candidates = await db.Orders
            .Include(o => o.ToStop)
            .Where(o => o.IsSimulated
                && o.Status == OrderStatus.ReadyForPickup
                && o.ToStop.ArrivalAt <= arrivedBefore
                && o.ToStop.ArrivalAt >= oldest)
            .ToListAsync(ct);

        var delivered = 0;
        foreach (var order in candidates)
        {
            // Deterministic per order (2 to 6 hours after arrival), so catching up gives the same time.
            var deliveredAt = order.ToStop.ArrivalAt!.Value + PickupDelay + TimeSpan.FromMinutes(order.Id % 240);
            if (deliveredAt > now)
            {
                continue;
            }

            order.Status = OrderStatus.Delivered;
            db.ShipmentEvents.Add(new ShipmentEvent
            {
                OrderId = order.Id,
                Type = ShipmentEventType.Delivered,
                StationId = order.ToStop.StationId,
                OccurredAt = deliveredAt,
                Note = "Alıcıya teslim edildi.",
            });
            delivered++;
        }

        if (delivered > 0)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    private static DateTime Min(DateTime a, DateTime b) => a <= b ? a : b;

    private static DateTime Max(DateTime a, DateTime b) => a >= b ? a : b;
}
