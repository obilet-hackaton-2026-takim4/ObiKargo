using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Orders;

/// <summary>
/// Cancels an order with everything that must happen together: the status claim, the capacity release
/// (<see cref="IReservationService.ReleaseAsync"/>), the refund payment and the Cancelled event. The manual admin
/// endpoint and the auto-cancel background job both come here, so the two paths cannot drift apart.
/// </summary>
/// <remarks>
/// The status move is claimed atomically inside a transaction (the SQL Server provider retries transient failures
/// only for user transactions inside the execution strategy, see <see cref="IReservationService"/> remarks): a
/// concurrent measure or status change on the same order sees zero rows and loses. <paramref name="from"/> names
/// the state the caller verified; when the order moved on anyway, the claim fails and nothing is written.
/// </remarks>
public interface IOrderCancellationService
{
    /// <summary>
    /// Cancels the order that is still in <paramref name="from"/>: frees its load on the trip segments, writes a
    /// (dummy) refund payment of the current total on the card used at checkout and records the Cancelled event at
    /// the boarding station, with the optional <paramref name="note"/> explaining why.
    /// </summary>
    /// <returns>False when the order is missing or no longer in <paramref name="from"/>; nothing was written then.</returns>
    Task<bool> CancelAsync(int orderId, OrderStatus from, string? note, CancellationToken ct = default);
}
