namespace ObiKargo.Api.Features.Simulation;

public sealed class SimulationOptions
{
    public const string SectionName = "Simulation";

    public bool Enabled { get; set; }
    public int IntervalSeconds { get; set; } = 60;
    /// <summary>How many simulated orders the job tries to book per tick (a failed booking is normal).</summary>
    public int OrdersPerTick { get; set; } = 2;
    /// <summary>One extra trip on every route, in both directions, is created at most this often; 0 disables it.</summary>
    public int RandomTripSeconds { get; set; } = 300;
}

/// <summary>
/// Keeps the dummy world moving so the product feels live (A4). Only the timer lives here; each tick runs
/// <see cref="SimulationEngine.RunTickAsync"/> in a fresh DI scope, and every
/// <see cref="SimulationOptions.RandomTripSeconds"/> one extra trip is created on every route, in both directions.
/// </summary>
public sealed class SimulationService(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<SimulationService> logger) : BackgroundService
{
    // Wall-clock time on purpose: this service is a singleton (the engine still uses the injected clock).
    private DateTime? _lastRandomTrip;
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = configuration.GetSection(SimulationOptions.SectionName).Get<SimulationOptions>() ?? new SimulationOptions();
        if (!options.Enabled)
        {
            logger.LogInformation("Simulation is disabled (Simulation:Enabled=false).");
            return;
        }

        // Set on start so the first extra trip waits a full interval instead of firing on the first tick.
        _lastRandomTrip = DateTime.UtcNow;
        var randomTripEvery = TimeSpan.FromSeconds(options.RandomTripSeconds);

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

            // Demo heartbeat: one extra trip on every route, no more often than RandomTripSeconds.
            if (randomTripEvery > TimeSpan.Zero && DateTime.UtcNow - _lastRandomTrip >= randomTripEvery)
            {
                await TryCreateRouteTripsAsync(stoppingToken);
            }
        }
    }

    /// <summary>One extra trip on every route; wrapped so a failure is logged but never stops the job.</summary>
    private async Task TryCreateRouteTripsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SimulationEngine>().CreateRouteTripsAsync(stoppingToken);
            // Only a successful call moves the interval forward; a failed one retries on the next tick.
            _lastRandomTrip = DateTime.UtcNow;
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Route trips creation failed");
        }
    }
}
