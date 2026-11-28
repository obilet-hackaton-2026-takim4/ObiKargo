namespace ObiKargo.Api.Features.Orders;

/// <summary>
/// Keeps the cargo load on <c>TripSegment</c> rows in line with an order after checkout (A5). Workstream C calls it from
/// the measurement and status endpoints. Besides <see cref="IOrderBookingService"/>, this is the only code that writes
/// <c>TripSegment.CargoKg</c> / <c>CargoDesi</c>.
/// </summary>
/// <remarks>
/// Both methods change the segment rows immediately with an atomic SQL update (so they never lose a race with the
/// booking flow or the simulation job) and change the tracked <c>Cargo</c> entity without saving it. Call them inside a
/// transaction and save afterwards, so that the segment update and your own changes commit or roll back together:
/// <code>
/// var strategy = db.Database.CreateExecutionStrategy();
/// await strategy.ExecuteAsync(async () =>
/// {
///     await using var tx = await db.Database.BeginTransactionAsync(ct);
///     await reservations.ApplyMeasurementAsync(orderId, request.Kg, request.Desi, ct);
///     // ... PriceCalculator.Settle, Cargo.PriceDifference, Order.TotalPrice/Status, Payment, ShipmentEvent ...
///     await db.SaveChangesAsync(ct);
///     await tx.CommitAsync(ct);
/// });
/// </code>
/// The execution strategy wrapper is required: the SQL Server provider is configured with retry-on-failure, which
/// rejects user-opened transactions outside it.
/// </remarks>
public interface IReservationService
{
    /// <summary>
    /// Moves the order's reserved load from what is currently booked (the previous measurement, or the declared values
    /// when it was never measured) to the real measurement, on every segment of its journey, and sets
    /// <c>Cargo.ActualKg</c> / <c>Cargo.ActualDesi</c>. Never rejects for capacity: the parcel is already at the counter.
    /// Does not compute the price difference; that is <c>PriceCalculator.Settle</c> in the measurement endpoint.
    /// </summary>
    /// <exception cref="KeyNotFoundException">No order with that id.</exception>
    Task ApplyMeasurementAsync(int orderId, decimal actualKg, decimal actualDesi, CancellationToken ct = default);

    /// <summary>
    /// Frees the order's whole load on its segments, for a cancellation. Idempotent per order: does nothing when the
    /// order is already <c>Cancelled</c>. Does not change the order status; the caller does.
    /// </summary>
    /// <exception cref="KeyNotFoundException">No order with that id.</exception>
    Task ReleaseAsync(int orderId, CancellationToken ct = default);
}
