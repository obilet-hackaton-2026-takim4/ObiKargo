namespace ObiKargo.Api.Features.Search;

/// <inheritdoc />
public sealed class TripSearchService : ITripSearchService
{
    // TODO(A1): real query. See docs/plan/A-cekirdek.md.
    public Task<IReadOnlyList<TripSearchResult>> SearchAsync(TripSearchQuery query, CancellationToken ct = default) =>
        throw new NotImplementedException("A1 is not implemented yet.");
}
