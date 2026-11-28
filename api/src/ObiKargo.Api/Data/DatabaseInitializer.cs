using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data.Seed;

namespace ObiKargo.Api.Data;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply pending EF Core migrations on start (creates the database when missing).</summary>
    public bool AutoMigrate { get; set; }
    /// <summary>Run <see cref="DbSeeder"/> on start.</summary>
    public bool Seed { get; set; }
}

public static class DatabaseInitializer
{
    /// <summary>
    /// Runs before the app starts listening, so no request ever sees a half-built database.
    /// SQL Server in Docker can accept connections a little after its healthcheck passes, hence the retries.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app, CancellationToken ct = default)
    {
        var options = app.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        if (!options.AutoMigrate && !options.Seed)
        {
            return;
        }

        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");
        const int maxAttempts = 10;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = app.Services.CreateAsyncScope();
                if (options.AutoMigrate)
                {
                    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(ct);
                }
                if (options.Seed)
                {
                    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(ct);
                }
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Database not ready (attempt {Attempt}/{Max}); retrying in 5 s", attempt, maxAttempts);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }
}
