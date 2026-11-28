using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Features.Shared;

namespace ObiKargo.Api.Features.Tracking;

/// <summary>Shipment tracking by tracking number. Owner: workstream A.</summary>
[ApiController]
[Route("api/public/tracking")]
[Tags("Public - Tracking")]
public sealed class TrackingController : ControllerBase
{
    /// <summary>Tracking numbers look like OBK followed by 10 digits. Lookup is case-insensitive.</summary>
    [HttpGet("{trackingNumber}")]
    [ProducesResponseType<TrackingResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<TrackingResult> Get(string trackingNumber)
    {
        // TODO(A): read Order + ShipmentEvents. The support chat (workstream C) calls the same service,
        // so put the query in a class (e.g. ITrackingService), not in this controller. See docs/plan/A-cekirdek.md.
        var normalized = trackingNumber.Trim().ToUpperInvariant();
        if (normalized != SampleData.TrackingNumber)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Gönderi bulunamadı",
                detail: $"'{trackingNumber}' takip numarasına ait bir gönderi yok. (Örnek veri: {SampleData.TrackingNumber})");
        }

        return Ok(SampleData.Tracking());
    }
}
