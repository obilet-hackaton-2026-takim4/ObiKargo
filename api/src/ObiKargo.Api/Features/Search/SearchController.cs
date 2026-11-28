using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Features.Shared;

namespace ObiKargo.Api.Features.Search;

/// <summary>Trip search for the customer funnel. Owner: workstream A.</summary>
[ApiController]
[Route("api/public/trips")]
[Tags("Public - Search")]
public sealed class SearchController : ControllerBase
{
    /// <summary>
    /// Trips on the given day that pass through both cities in the right order and still have room for the parcel
    /// on every segment in between, cheapest first.
    /// </summary>
    [HttpGet("search")]
    [ProducesResponseType<IReadOnlyList<TripSearchResult>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<TripSearchResult>> Search([FromQuery] TripSearchQuery query)
    {
        if (query.Kg <= 0 && query.Desi <= 0)
        {
            ModelState.AddModelError(nameof(query.Kg), "Kg veya desi değerlerinden en az biri sıfırdan büyük olmalıdır.");
            return ValidationProblem(ModelState);
        }

        // TODO(A): replace with the real query. Capacity rule: Domain/Capacity/CapacityCalculator, price: Domain/Pricing/PriceCalculator.
        // See docs/plan/A-cekirdek.md. Cache the result for ~30 s keyed by (from, to, date) and evict on booking.
        return Ok(SampleData.SearchResults(query.Date));
    }
}
