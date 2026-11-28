using Microsoft.AspNetCore.Mvc;

namespace ObiKargo.Api.Features.Tracking;

/// <summary>Shipment tracking by tracking number. Owner: workstream A.</summary>
[ApiController]
[Route("api/public/tracking")]
[Tags("Public - Tracking")]
public sealed class TrackingController(ITrackingService tracking) : ControllerBase
{
    /// <summary>Tracking numbers look like OBK followed by 10 digits. Lookup is case-insensitive.</summary>
    [HttpGet("{trackingNumber}")]
    [ProducesResponseType<TrackingResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TrackingResult>> Get(string trackingNumber, CancellationToken ct)
    {
        var result = await tracking.FindAsync(trackingNumber, ct);
        if (result is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Gönderi bulunamadı",
                detail: $"'{trackingNumber}' takip numarasına ait bir gönderi bulunamadı.");
        }

        return Ok(result);
    }
}
