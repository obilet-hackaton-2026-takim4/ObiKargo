using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Common;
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
public sealed class ShipmentsController : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.ShipmentsView)]
    public ActionResult<Paged<ShipmentListItem>> List([FromQuery] ShipmentListQuery query)
    {
        var items = SampleData.Shipments();
        return Ok(new Paged<ShipmentListItem>(items, query.Page, query.PageSize, items.Count));
    }

    [HttpGet("{orderId:int}")]
    [HasPermission(Permissions.ShipmentsView)]
    [ProducesResponseType<ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<ShipmentDetail> Get(int orderId) => Ok(SampleData.ShipmentDetail());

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

    [HttpPost("{orderId:int}/status")]
    [HasPermission(Permissions.ShipmentsMeasure)]
    [ProducesResponseType<ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public ActionResult<ShipmentDetail> UpdateStatus(int orderId, [FromBody] UpdateShipmentStatusRequest request) =>
        Ok(SampleData.ShipmentDetail());
}
