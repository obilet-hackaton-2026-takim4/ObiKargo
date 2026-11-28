namespace ObiKargo.Api.Features.Tracking;

/// <inheritdoc />
public sealed class TrackingService : ITrackingService
{
    // TODO(A3): real lookup. See docs/plan/A-cekirdek.md.
    public Task<TrackingResult?> FindAsync(string trackingNumber, CancellationToken ct = default) =>
        throw new NotImplementedException("A3 is not implemented yet.");
}
