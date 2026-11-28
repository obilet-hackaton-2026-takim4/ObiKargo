using Microsoft.AspNetCore.Mvc;

namespace ObiKargo.Api.Features.Search;

/// <summary>Trip search for the customer funnel. Owner: workstream A.</summary>
[ApiController]
[Route("api/public/trips")]
[Tags("Public - Search")]
public sealed class SearchController(ITripSearchService search) : ControllerBase
{
    /// <summary>
    /// Trips on the given day that pass through both cities in the right order and still have room for the parcel
    /// on every segment in between, ordered by departure from the boarding stop.
    /// </summary>
    [HttpGet("search")]
    [ProducesResponseType<IReadOnlyList<TripSearchResult>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<TripSearchResult>>> Search(
        [FromQuery] TripSearchQuery query,
        CancellationToken ct)
    {
        if (query.Kg <= 0 && query.Desi <= 0)
        {
            ModelState.AddModelError(nameof(query.Kg), "Kg veya desi değerlerinden en az biri sıfırdan büyük olmalıdır.");
        }

        // Date is a value type, so a missing parameter binds to DateOnly.MinValue and [Required] cannot catch it.
        if (query.Date == default)
        {
            ModelState.AddModelError(nameof(query.Date), "Gün gereklidir.");
        }

        if (query.FromCityId == query.ToCityId)
        {
            ModelState.AddModelError(nameof(query.ToCityId), "Kalkış ve varış ili aynı olamaz.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        return Ok(await search.SearchAsync(query, ct));
    }
}
