using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Orders;

/// <summary>
/// One tick of the paid-order auto-cancel. <see cref="OrderAutoCancelService"/> calls <see cref="RunAsync"/> on a
/// timer in a fresh scope; tests call it directly with a fake clock. Every order is cancelled on its own: one
/// failing order is logged and the next one still runs.
/// </summary>
public sealed class OrderAutoCancelEngine(
    AppDbContext db,
    IOrderCancellationService cancellations,
    TimeProvider clock,
    IOptions<OrderAutoCancelOptions> options,
    ILogger<OrderAutoCancelEngine> logger)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        var grace = TimeSpan.FromMinutes(Math.Max(0, options.Value.AutoCancelGraceMinutes));
        var cutoff = clock.GetUtcNow().UtcDateTime - grace;

        // Judged by the boarding stop's departure time (UTC), not by the trip status, which the simulation job
        // moves separately; the last stop has no departure and never matches. Paid only: an order the station
        // already accepted travels with the bus even when it was late.
        var orderIds = await db.Orders
            .AsNoTracking()
            .Where(o => o.Status == OrderStatus.Paid && o.FromStop.DepartureAt < cutoff)
            .OrderBy(o => o.Id)
            .Select(o => o.Id)
            .ToListAsync(ct);

        var cancelled = 0;
        foreach (var orderId in orderIds)
        {
            try
            {
                // The claim inside still demands Paid, so an order measured or cancelled meanwhile is skipped.
                if (await cancellations.CancelAsync(orderId, OrderStatus.Paid, Note(), ct))
                {
                    cancelled++;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Auto-cancel of order {OrderId} failed", orderId);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        logger.LogInformation(
            "Auto-cancel run: {Count} paid order(s) whose boarding stop departed more than {Grace} minutes ago were cancelled.",
            cancelled, options.Value.AutoCancelGraceMinutes);

        string Note() => "Otobüs kalktıktan sonra gişeye getirilmedi; gönderi otomatik iptal edildi ve ödemesi iade edildi.";
    }
}
