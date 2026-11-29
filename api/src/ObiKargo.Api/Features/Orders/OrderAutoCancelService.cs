using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Orders;

public sealed class OrderAutoCancelOptions
{
    public const string SectionName = "Orders";

    public bool AutoCancelEnabled { get; set; } = true;
    public int AutoCancelIntervalSeconds { get; set; } = 300;
    /// <summary>How long after the boarding stop's scheduled departure a still-Paid order is kept before it is cancelled.</summary>
    public int AutoCancelGraceMinutes { get; set; } = 60;
}

/// <summary>
/// Cancels paid orders that were never brought to the station: when the boarding stop's scheduled departure is
/// more than <see cref="OrderAutoCancelOptions.AutoCancelGraceMinutes"/> minutes in the past and the order is still
/// <see cref="OrderStatus.Paid"/>, the bus has left without the parcel, so the order is cancelled (refund payment,
/// freed capacity) through <see cref="IOrderCancellationService"/>. Only the timer lives here; each tick runs
/// <see cref="OrderAutoCancelEngine.RunAsync"/> in a fresh DI scope, exactly like the simulation job.
/// </summary>
public sealed class OrderAutoCancelService(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<OrderAutoCancelService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = configuration.GetSection(OrderAutoCancelOptions.SectionName).Get<OrderAutoCancelOptions>()
            ?? new OrderAutoCancelOptions();
        if (!options.AutoCancelEnabled)
        {
            logger.LogInformation("Order auto-cancel is disabled (Orders:AutoCancelEnabled=false).");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(10, options.AutoCancelIntervalSeconds)));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<OrderAutoCancelEngine>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // A failed run must never take the API down; the next run retries.
                logger.LogError(ex, "Order auto-cancel run failed");
            }
        }
    }
}
