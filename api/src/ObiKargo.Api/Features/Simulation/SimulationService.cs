using ObiKargo.Api.Data.Seed;

namespace ObiKargo.Api.Features.Simulation;

public sealed class SimulationOptions
{
    public const string SectionName = "Simulation";

    public bool Enabled { get; set; }
    public int IntervalSeconds { get; set; } = 60;
}

/// <summary>
/// Keeps the dummy world moving so the product feels live. Owner: workstream A.
/// Done here: keep the trip horizon rolling forward.
/// TODO(A), see docs/plan/A-cekirdek.md: sell seats on upcoming trips, create simulated orders from "other customers"
/// (IsSimulated = true), move trip status Scheduled -> Departed -> Completed by the clock, and write the matching
/// ShipmentEvents so tracking pages stay consistent with stop times and places.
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
                var added = await scope.ServiceProvider.GetRequiredService<DbSeeder>().EnsureTripsAsync(stoppingToken);
                if (added > 0)
                {
                    logger.LogInformation("Simulation added {Count} trips to keep the horizon full", added);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // A failed tick must never take the API down; the next tick retries.
                logger.LogError(ex, "Simulation tick failed");
            }
        }
    }
}
