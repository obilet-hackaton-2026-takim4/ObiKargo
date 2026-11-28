namespace ObiKargo.Api.Features.Search;

/// <summary>Trip search for the customer funnel (A1). The result cache (A7) will sit inside the implementation.</summary>
public interface ITripSearchService
{
    /// <summary>
    /// Trips departing from <c>FromCityId</c> on the given Turkey day that later stop in <c>ToCityId</c> and still have
    /// room for the parcel on every segment in between, ordered by departure from the boarding stop.
    /// </summary>
    Task<IReadOnlyList<TripSearchResult>> SearchAsync(TripSearchQuery query, CancellationToken ct = default);
}
