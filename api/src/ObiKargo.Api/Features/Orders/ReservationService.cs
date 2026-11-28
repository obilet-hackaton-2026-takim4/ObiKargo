using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Features.Orders;

/// <inheritdoc />
public sealed class ReservationService(AppDbContext db, ISearchCache searchCache) : IReservationService
{
    public async Task ApplyMeasurementAsync(int orderId, decimal actualKg, decimal actualDesi, CancellationToken ct = default)
    {
        if (actualKg < 0m || actualDesi < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(actualKg), "Measured kg and desi cannot be negative.");
        }

        var order = await LoadAsync(orderId, ct);
        var cargo = order.Cargo;

        // What the segments currently hold for this order: the last measurement, or the declaration if never measured.
        var deltaKg = actualKg - (cargo.ActualKg ?? cargo.DeclaredKg);
        var deltaDesi = actualDesi - (cargo.ActualDesi ?? cargo.DeclaredDesi);

        // A cancelled order no longer holds anything on the bus; only record the measurement.
        if (order.Status != OrderStatus.Cancelled)
        {
            await ShiftLoadAsync(order, deltaKg, deltaDesi, ct);
        }

        cargo.ActualKg = actualKg;
        cargo.ActualDesi = actualDesi;
    }

    public async Task ReleaseAsync(int orderId, CancellationToken ct = default)
    {
        var order = await LoadAsync(orderId, ct);
        if (order.Status == OrderStatus.Cancelled)
        {
            return;
        }

        var cargo = order.Cargo;
        await ShiftLoadAsync(order, -(cargo.ActualKg ?? cargo.DeclaredKg), -(cargo.ActualDesi ?? cargo.DeclaredDesi), ct);
    }

    private async Task<Order> LoadAsync(int orderId, CancellationToken ct) =>
        await db.Orders
            .Include(o => o.Cargo)
            .Include(o => o.FromStop)
            .Include(o => o.ToStop)
            .SingleOrDefaultAsync(o => o.Id == orderId, ct)
        ?? throw new KeyNotFoundException($"Order {orderId} not found.");

    /// <summary>
    /// Atomic "CargoKg = CargoKg + delta" on the journey's segments. Runs in the caller's transaction when one is open.
    /// The result is floored at zero so a rounding slip can never leave a negative load.
    /// </summary>
    private async Task ShiftLoadAsync(Order order, decimal deltaKg, decimal deltaDesi, CancellationToken ct)
    {
        if (deltaKg == 0m && deltaDesi == 0m)
        {
            return;
        }

        var fromSequence = order.FromStop.Sequence;
        var toSequence = order.ToStop.Sequence;

        await db.TripSegments
            .Where(s => s.TripId == order.TripId && s.Sequence >= fromSequence && s.Sequence < toSequence)
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.CargoKg, s => s.CargoKg + deltaKg < 0m ? 0m : s.CargoKg + deltaKg)
                .SetProperty(s => s.CargoDesi, s => s.CargoDesi + deltaDesi < 0m ? 0m : s.CargoDesi + deltaDesi),
                ct);

        // The free capacity shown by search changed; do not serve it from the cache.
        searchCache.InvalidateTrip(order.TripId);
    }
}
