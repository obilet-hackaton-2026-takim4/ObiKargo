using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
using ObiKargo.Api.Features.Tracking;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Shipments;

public sealed class ShipmentListQuery : PageQuery
{
    /// <summary>OrderStatus name, e.g. "Paid".</summary>
    public string? Status { get; set; }
    public string? TrackingNumber { get; set; }
    /// <summary>Local (Europe/Istanbul) day of the trip's departure.</summary>
    public DateOnly? Date { get; set; }
    /// <summary>Ignored for company users.</summary>
    public int? CompanyId { get; set; }
}

public sealed record ShipmentListItem(
    int OrderId,
    string TrackingNumber,
    string Status,
    string StatusText,
    int CompanyId,
    string CompanyName,
    string SenderName,
    string ReceiverName,
    string FromCity,
    string ToCity,
    DateTime TripDepartureAt,
    decimal DeclaredKg,
    decimal DeclaredDesi,
    decimal? ActualKg,
    decimal? ActualDesi,
    decimal TotalPrice,
    decimal? PriceDifference,
    DateTime CreatedAt);

/// <param name="Type">PaymentType name: Charge, ExtraCharge or Refund.</param>
public sealed record ShipmentPayment(string Type, string Status, decimal Amount, string? CardLast4, DateTime CreatedAt);

public sealed record ShipmentDetail(
    ShipmentListItem Shipment,
    string SenderPhone,
    string SenderEmail,
    string ReceiverPhone,
    string? Description,
    IReadOnlyList<TrackingEvent> Events,
    IReadOnlyList<ShipmentPayment> Payments);

public sealed class MeasureRequest
{
    [Range(0, 1000)]
    public decimal ActualKg { get; set; }

    [Range(0, 1000)]
    public decimal ActualDesi { get; set; }
}

/// <param name="PriceDifference">Actual minus declared. Positive = extra charge, negative = refund.</param>
/// <param name="Settlement">None, ExtraCharge or Refund.</param>
public sealed record MeasureResponse(
    int OrderId,
    decimal DeclaredPrice,
    decimal ActualPrice,
    decimal PriceDifference,
    string Settlement);

public sealed class UpdateShipmentStatusRequest
{
    /// <summary>OrderStatus name. Allowed manual moves: ReadyForPickup -> Delivered, Paid/Accepted -> Cancelled.</summary>
    [Required]
    public string Status { get; set; } = string.Empty;
}

/// <summary>Cargo movements and the drop-off measurement. Owner: workstream C (uses workstream A's PriceCalculator).</summary>
[ApiController]
[Route("api/admin/shipments")]
[Tags("Admin - Shipments")]
public sealed class ShipmentsController(AppDbContext db, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.ShipmentsView)]
    public async Task<ActionResult<Paged<ShipmentListItem>>> List([FromQuery] ShipmentListQuery query, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(query.CompanyId);
        var orders = db.Orders.AsNoTracking();
        if (companyId is { } scopedCompanyId)
        {
            orders = orders.Where(o => o.CompanyId == scopedCompanyId);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!TryParseStatus(query.Status, out var status))
            {
                ModelState.AddModelError(nameof(query.Status),
                    "Geçersiz durum. Geçerli değerler: Paid, Accepted, InTransit, ReadyForPickup, Delivered, Cancelled.");
                return ValidationProblem(ModelState);
            }

            orders = orders.Where(o => o.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.TrackingNumber))
        {
            // Tracking numbers are stored uppercase; the contract promises a case-insensitive lookup.
            var trackingNumber = query.TrackingNumber.Trim().ToUpperInvariant();
            orders = orders.Where(o => o.TrackingNumber == trackingNumber);
        }

        if (query.Date is { } day)
        {
            var (startUtc, endUtc) = IstanbulTime.DayRangeUtc(day);
            orders = orders.Where(o => o.Trip.DepartureAt >= startUtc && o.Trip.DepartureAt < endUtc);
        }

        var totalCount = await orders.CountAsync(ct);
        var rows = await orders
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(o => new ShipmentRow(
                o.Id,
                o.TrackingNumber,
                o.Status,
                o.CompanyId,
                o.Company.Name,
                o.Customer.FullName,
                o.ReceiverFullName,
                o.FromStop.Station.District.City.Name,
                o.ToStop.Station.District.City.Name,
                o.Trip.DepartureAt,
                o.Cargo.DeclaredKg,
                o.Cargo.DeclaredDesi,
                o.Cargo.ActualKg,
                o.Cargo.ActualDesi,
                o.TotalPrice,
                o.Cargo.PriceDifference,
                o.CreatedAt))
            .ToListAsync(ct);

        var items = rows.Select(r => new ShipmentListItem(
            r.OrderId,
            r.TrackingNumber,
            r.Status.ToString(),
            TrackingTexts.Status(r.Status),
            r.CompanyId,
            r.CompanyName,
            r.SenderName,
            r.ReceiverName,
            r.FromCity,
            r.ToCity,
            r.TripDepartureAt,
            r.DeclaredKg,
            r.DeclaredDesi,
            r.ActualKg,
            r.ActualDesi,
            r.TotalPrice,
            r.PriceDifference,
            r.CreatedAt)).ToList();

        return Ok(new Paged<ShipmentListItem>(items, query.Page, query.PageSize, totalCount));
    }

    [HttpGet("{orderId:int}")]
    [HasPermission(Permissions.ShipmentsView)]
    [ProducesResponseType<ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShipmentDetail>> Get(int orderId, CancellationToken ct)
    {
        // A company user may only see its own orders; another company's order is indistinguishable from a missing one.
        var companyId = currentUser.ScopeCompanyId(null);
        var order = await DetailQuery(orderId, companyId)
            .AsNoTracking()
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

        return order is null ? ShipmentNotFound() : Ok(MapDetail(order));
    }

    /// <summary>
    /// The company weighs/measures the parcel at drop-off and enters the real values. The server recalculates the price
    /// with the tariff copy stored on the order and records an extra charge or a (dummy) card refund for the difference.
    /// </summary>
    [HttpPost("{orderId:int}/measure")]
    [HasPermission(Permissions.ShipmentsMeasure)]
    [ProducesResponseType<MeasureResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public ActionResult<MeasureResponse> Measure(int orderId, [FromBody] MeasureRequest request)
    {
        if (request.ActualKg <= 0 && request.ActualDesi <= 0)
        {
            ModelState.AddModelError(nameof(request.ActualKg), "Kg veya desi değerlerinden en az biri sıfırdan büyük olmalıdır.");
            return ValidationProblem(ModelState);
        }

        // TODO(C): PriceCalculator.Settle with the order's tariff copy; set Cargo.Actual*, PriceDifference, Order.TotalPrice,
        // status Paid -> Accepted, add a Payment (ExtraCharge/Refund) and a ShipmentEvent, and correct the booked kg/desi on
        // the trip segments. 409 when already measured. See docs/plan/C-sunucu-admin.md.
        return Ok(SampleData.Measure(orderId));
    }

    /// <summary>
    /// Manual status moves (docs/plan/kararlar.md): ReadyForPickup -> Delivered and Paid/Accepted -> Cancelled.
    /// InTransit and ReadyForPickup come from the simulation, so they have no action here.
    /// </summary>
    [HttpPost("{orderId:int}/status")]
    [HasPermission(Permissions.ShipmentsMeasure)]
    [ProducesResponseType<ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDetail>> UpdateStatus(
        int orderId,
        [FromBody] UpdateShipmentStatusRequest request,
        CancellationToken ct)
    {
        if (!TryParseStatus(request.Status, out var target))
        {
            ModelState.AddModelError(nameof(request.Status),
                "Geçersiz durum. Geçerli değerler: Paid, Accepted, InTransit, ReadyForPickup, Delivered, Cancelled.");
            return ValidationProblem(ModelState);
        }

        // The company scope comes first: another company's order is indistinguishable from a missing one.
        var companyId = currentUser.ScopeCompanyId(null);
        var order = await DetailQuery(orderId, companyId).FirstOrDefaultAsync(ct);
        if (order is null)
        {
            return ShipmentNotFound();
        }

        if (!IsAllowedManualTransition(order.Status, target))
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Durum değişikliği yapılamaz",
                detail: $"Bu gönderi {TrackingTexts.Status(order.Status)} durumunda; " +
                    $"{TrackingTexts.Status(target)} durumuna elle geçilemez.");
        }

        order.Status = target;
        // A cancellation does NOT release the booked kg/desi on the trip segments: only the booking (A2) and the
        // measurement correction (A5) services write segment load (docs/plan/A-cekirdek.md).
        order.Events.Add(new ShipmentEvent
        {
            Type = target == OrderStatus.Delivered ? ShipmentEventType.Delivered : ShipmentEventType.Cancelled,
            Station = target == OrderStatus.Delivered ? order.ToStop.Station : order.FromStop.Station,
            OccurredAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);

        return Ok(MapDetail(order));
    }

    /// <summary>Company-scoped order query with every navigation the detail response needs.</summary>
    private IQueryable<Order> DetailQuery(int orderId, int? companyId) =>
        db.Orders
            .Where(o => o.Id == orderId && (companyId == null || o.CompanyId == companyId))
            .Include(o => o.Customer)
            .Include(o => o.Company)
            .Include(o => o.Cargo)
            .Include(o => o.Trip)
            .Include(o => o.FromStop).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(o => o.ToStop).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(o => o.Events).ThenInclude(e => e.Station).ThenInclude(s => s!.District).ThenInclude(d => d.City)
            .Include(o => o.Payments);

    private ActionResult ShipmentNotFound() => Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Gönderi bulunamadı",
        detail: "Bu gönderiye ait bir kayıt yok.");

    private static bool IsAllowedManualTransition(OrderStatus from, OrderStatus to) => (from, to) switch
    {
        (OrderStatus.ReadyForPickup, OrderStatus.Delivered) => true,
        (OrderStatus.Paid, OrderStatus.Cancelled) => true,
        (OrderStatus.Accepted, OrderStatus.Cancelled) => true,
        _ => false,
    };

    /// <summary>Accepts only OrderStatus names (case-insensitive), not numeric values: the contract says "OrderStatus name".</summary>
    private static bool TryParseStatus(string value, out OrderStatus status)
    {
        var trimmed = value.Trim();
        foreach (var name in Enum.GetNames<OrderStatus>())
        {
            if (string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                status = Enum.Parse<OrderStatus>(name);
                return true;
            }
        }

        status = default;
        return false;
    }

    private static ShipmentDetail MapDetail(Order order)
    {
        var events = order.Events
            .OrderBy(e => e.OccurredAt)
            .ThenBy(e => e.Id)
            .Select(e => new TrackingEvent(
                e.Type.ToString(),
                TrackingTexts.EventTitle(e.Type),
                e.Note,
                e.OccurredAt,
                e.Station?.District.City.Name,
                e.Station?.District.Name,
                e.Station?.Name))
            .ToList();

        var payments = order.Payments
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .Select(p => new ShipmentPayment(
                p.Type.ToString(),
                p.Status.ToString(),
                p.Amount,
                p.CardLast4,
                p.CreatedAt))
            .ToList();

        var shipment = new ShipmentListItem(
            order.Id,
            order.TrackingNumber,
            order.Status.ToString(),
            TrackingTexts.Status(order.Status),
            order.CompanyId,
            order.Company.Name,
            order.Customer.FullName,
            order.ReceiverFullName,
            order.FromStop.Station.District.City.Name,
            order.ToStop.Station.District.City.Name,
            order.Trip.DepartureAt,
            order.Cargo.DeclaredKg,
            order.Cargo.DeclaredDesi,
            order.Cargo.ActualKg,
            order.Cargo.ActualDesi,
            order.TotalPrice,
            order.Cargo.PriceDifference,
            order.CreatedAt);

        return new ShipmentDetail(
            shipment,
            order.Customer.Phone,
            order.Customer.Email,
            order.ReceiverPhone,
            order.Cargo.Description,
            events,
            payments);
    }

    /// <summary>Shape projected in SQL; enum labels are resolved in memory because the enum is stored as a string.</summary>
    private sealed record ShipmentRow(
        int OrderId,
        string TrackingNumber,
        OrderStatus Status,
        int CompanyId,
        string CompanyName,
        string SenderName,
        string ReceiverName,
        string FromCity,
        string ToCity,
        DateTime TripDepartureAt,
        decimal DeclaredKg,
        decimal DeclaredDesi,
        decimal? ActualKg,
        decimal? ActualDesi,
        decimal TotalPrice,
        decimal? PriceDifference,
        DateTime CreatedAt);
}
