using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Orders;

/// <inheritdoc />
public sealed class OrderCancellationService(AppDbContext db, IReservationService reservations, TimeProvider clock)
    : IOrderCancellationService
{
    public async Task<bool> CancelAsync(int orderId, OrderStatus from, string? note, CancellationToken ct = default)
    {
        // The manual endpoint has the order loaded already; the identity map returns that same tracked instance,
        // with the navigations below attached either way.
        var order = await db.Orders
            .Include(o => o.Events)
            .Include(o => o.Payments)
            .Include(o => o.FromStop).ThenInclude(s => s.Station)
            .SingleOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return false;
        }

        var now = clock.GetUtcNow().UtcDateTime;

        // The move must win atomically: a concurrent measure or status change on the same order must lose. The SQL
        // Server provider retries transient failures, which only works with user transactions inside the execution
        // strategy (see IReservationService remarks).
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<bool>(async token =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(token);

            // First mover wins: only the call that flips 'from' -> Cancelled inside the transaction cancels.
            var claimed = await db.Orders
                .Where(o => o.Id == order.Id && o.Status == from)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled), token);
            if (claimed == 0)
            {
                return false;
            }

            // A cancellation frees the order's booked kg/desi on the trip segments via A5, in the same transaction.
            // It runs after the claim: the tracked order still carries the pre-claim status, so the release is not
            // mistaken for a no-op (ReleaseAsync skips already-cancelled orders).
            await reservations.ReleaseAsync(order.Id, token);

            order.Status = OrderStatus.Cancelled;
            order.Events.Add(new ShipmentEvent
            {
                Type = ShipmentEventType.Cancelled,
                Station = order.FromStop.Station,
                OccurredAt = now,
                Note = note,
            });
            // Dummy card refund of the current total, on the card charged at checkout (no real provider).
            order.Payments.Add(new Payment
            {
                Type = PaymentType.Refund,
                Status = PaymentStatus.Succeeded,
                Amount = order.TotalPrice,
                CardLast4 = order.Payments.FirstOrDefault(p => p.Type == PaymentType.Charge)?.CardLast4,
                CreatedAt = now,
            });

            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return true;
        }, ct);
    }
}
