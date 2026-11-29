using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The production model targets SQL Server. Tests run on in-memory SQLite, which cannot generate a rowversion
/// and does not know nvarchar(max), so those two columns are remapped here. Nothing else differs.
/// </summary>
public sealed class SqliteAppDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<TripSegment>().Property(x => x.RowVersion).IsRowVersion().ValueGeneratedNever().IsConcurrencyToken(false);
        b.Entity<Order>().Property(x => x.ExtrasJson).HasColumnType("TEXT");
    }
}

/// <summary>Boots the real API (Program.cs) against a private, seeded SQLite database. Derivable to swap services.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SiteAdminPassword = "Site-Test-1!";
    public const string CompanyPassword = "Company-Test-1!";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    /// <summary>
    /// Extra host setup for the few tests that need different settings than the shared ones, applied after them.
    /// The rate limit is off for the shared factory because every test request comes from one peer; RateLimitTests
    /// turns it on with small numbers through this hook.
    /// </summary>
    public Action<IWebHostBuilder>? ExtraWebHostSetup { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // UseSetting (not ConfigureAppConfiguration) because Program.cs reads these before the host is built.
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-at-least-32-bytes-long");
        builder.UseSetting("Database:AutoMigrate", "false");
        builder.UseSetting("Database:Seed", "false");
        builder.UseSetting("Simulation:Enabled", "false");
        builder.UseSetting("RateLimit:Enabled", "false");
        // Same treatment as the simulation: tests drive the engine directly with their own clock.
        builder.UseSetting("Orders:AutoCancelEnabled", "false");
        builder.UseSetting("Seed:SiteAdminPassword", SiteAdminPassword);
        builder.UseSetting("Seed:CompanyUserPassword", CompanyPassword);
        ExtraWebHostSetup?.Invoke(builder);

        builder.ConfigureServices(services =>
        {
            var efRegistrations = services
                .Where(d => d.ServiceType == typeof(AppDbContext)
                    || d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                    || (d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(AppDbContext))))
                .ToList();
            foreach (var descriptor in efRegistrations)
            {
                services.Remove(descriptor);
            }

            services.AddSingleton(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
            services.AddScoped<AppDbContext, SqliteAppDbContext>();
            ConfigureTestServices(services);
        });
    }

    /// <summary>Override point for test classes: swap service registrations (e.g. the LLM client).</summary>
    protected virtual void ConfigureTestServices(IServiceCollection services)
    {
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
