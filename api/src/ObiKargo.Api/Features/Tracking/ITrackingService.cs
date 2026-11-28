namespace ObiKargo.Api.Features.Tracking;

/// <summary>
/// Shipment lookup by tracking number (A3). Used by <c>GET /api/public/tracking/{trackingNumber}</c> and by the support
/// chat's "track shipment" tool (workstream C).
/// </summary>
public interface ITrackingService
{
    /// <summary>Case-insensitive, surrounding spaces ignored. Null when no order has that number.</summary>
    Task<TrackingResult?> FindAsync(string trackingNumber, CancellationToken ct = default);
}
