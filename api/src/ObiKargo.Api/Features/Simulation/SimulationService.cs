namespace ObiKargo.Api.Features.Simulation;

public sealed class SimulationOptions
{
    public const string SectionName = "Simulation";

    public bool Enabled { get; set; }
    public int IntervalSeconds { get; set; } = 60;
    /// <summary>How many simulated orders the job tries to book per tick (a failed booking is normal).</summary>
    public int OrdersPerTick { get; set; } = 2;
}

/// <summary>
/// Keeps the dummy world moving so the product feels live (A4). Only the timer lives here; each tick runs
/// <see cref="SimulationEngine.RunTickAsync"/> in a fresh DI scope.
/// </summary>
public sealed class SimulationService(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<SimulationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = configuration.GetSection(SimulationOptions.SectionName).Get<SimulationOptions>() ?? new SimulationOptions();
        if (!options.Enabled)
        {
            logger.LogInformation("Simulation is disabled (Simulation:Enabled=false).");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(10, options.IntervalSeconds)));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SimulationEngine>().RunTickAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // A failed tick must never take the API down; the next tick retries.
                logger.LogError(ex, "Simulation tick failed");
            }
        }
    }
}
