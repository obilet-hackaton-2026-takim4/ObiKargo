using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>
/// A handled booking conflict is not news: the booking retries or answers "no capacity". EF Core nevertheless reports
/// every failed SaveChanges at Error level, and a retried tracking number also leaves the rejected statement under
/// <c>Database.Command</c> at Error level; Sentry turns Error-level logs into issues, so both categories are turned
/// down to Critical in appsettings.json. These tests keep that filter targeted: nothing else may go quiet, above all
/// unhandled exceptions.
/// </summary>
public class ErrorLoggingTests(ErrorLoggingTests.LoggingFactory fixture) : IClassFixture<ErrorLoggingTests.LoggingFactory>
{
    private const string EfUpdate = "Microsoft.EntityFrameworkCore.Update";
    private const string EfCommand = "Microsoft.EntityFrameworkCore.Database.Command";

    /// <summary>The category the request pipeline reports an unhandled exception under, before it answers 500.</summary>
    private const string UnhandledException = "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware";

    /// <summary>Keeps every record the application logs at Error or above, with the levels of appsettings.json applied.</summary>
    public sealed class ErrorCapture : ILoggerProvider
    {
        public ConcurrentQueue<(string Category, LogLevel Level, Exception? Error)> Records { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Recorder(categoryName, Records);

        public void Dispose()
        {
        }

        private sealed class Recorder(
            string category,
            ConcurrentQueue<(string Category, LogLevel Level, Exception? Error)> records) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (logLevel >= LogLevel.Error)
                {
                    records.Enqueue((category, logLevel, exception));
                }
            }
        }
    }

    /// <summary>
    /// Makes the one booking whose sender address is armed fail in the database itself: its next command throws, the
    /// way a broken statement does. Neither a concurrency conflict nor a unique index, so nobody handles it.
    /// </summary>
    public sealed class BrokenCommand : DbCommandInterceptor
    {
        private string? _senderEmail;

        public void Arm(string senderEmail) => _senderEmail = senderEmail;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Fail(eventData);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Fail(eventData);
            return ValueTask.FromResult(result);
        }

        private void Fail(CommandEventData eventData)
        {
            var armed = _senderEmail is not null && eventData.Context is { } context && context.ChangeTracker.Entries<Order>()
                .Any(e => e.State == EntityState.Added && e.Entity.Customer.Email == _senderEmail);
            if (!armed)
            {
                return;
            }

            _senderEmail = null;
            throw new SqliteException("SQLite Error 11: 'database disk image is malformed'.", 11, 11);
        }
    }

    /// <summary>
    /// The shared test host with the capture registered, plus what it needs to see EF's own logging: <c>AddDbContext</c>
    /// hands EF the application's service provider in production, the bare context options of the test host do not, so
    /// EF logs nothing there unless the logger factory is set explicitly.
    /// </summary>
    public sealed class LoggingFactory : ApiFactory
    {
        public ErrorCapture Errors { get; } = new();

        public BrokenCommand BrokenCommand { get; } = new();

        public TrackingNumberCollision Collision { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.AddSingleton<ILoggerProvider>(Errors);

            // TestSupport registers one options object for SQLite; rebuild it with EF logging and the interceptors added.
            var sqlite = (DbContextOptions<AppDbContext>)services
                .Single(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)).ImplementationInstance!;
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddSingleton(sp => new DbContextOptionsBuilder<AppDbContext>(sqlite)
                .UseLoggerFactory(sp.GetRequiredService<ILoggerFactory>())
                .AddInterceptors(BrokenCommand, Collision)
                .Options);
        }
    }

    [Fact]
    public void Only_the_already_handled_EF_categories_are_silenced()
    {
        var loggers = fixture.Services.GetRequiredService<ILoggerFactory>();

        // Both categories carry an error from a path the application already handles: the failed SaveChanges of a
        // booking conflict (Update) and the rejected statement of a tracking-number retry (Database.Command).
        Assert.False(loggers.CreateLogger(EfUpdate).IsEnabled(LogLevel.Error));
        Assert.True(loggers.CreateLogger(EfUpdate).IsEnabled(LogLevel.Critical));
        Assert.False(loggers.CreateLogger(EfCommand).IsEnabled(LogLevel.Error));
        Assert.True(loggers.CreateLogger(EfCommand).IsEnabled(LogLevel.Critical));

        // Nothing else goes quiet: an unhandled exception still reaches Error level under the pipeline's category.
        Assert.True(loggers.CreateLogger("ObiKargo.Api.Check").IsEnabled(LogLevel.Error));
        Assert.True(loggers.CreateLogger(UnhandledException).IsEnabled(LogLevel.Error));
    }

    [Fact]
    public async Task A_handled_tracking_number_collision_is_not_reported_as_a_failed_save()
    {
        fixture.Errors.Records.Clear();

        // Two bookings picked the same number: the database rejected one insert and the retry came back with a new one.
        await BookingTestHelpers.AssertTakenNumberIsRetriedAsync(fixture.Services, fixture.Collision);

        // Neither category may reach Error level: both errors belong to the handled path, and the helper already proved
        // the retry succeeded with a fresh number. Real failures still surface through the pipeline's own category,
        // as the next test shows.
        Assert.DoesNotContain(fixture.Errors.Records, r => r.Category == EfUpdate);
        Assert.DoesNotContain(fixture.Errors.Records, r => r.Category == EfCommand);
    }

    [Fact]
    public async Task An_unhandled_database_error_is_still_reported_as_an_error_and_answered_with_a_trace_id()
    {
        var trip = await BookableTripAsync();
        fixture.Errors.Records.Clear();
        fixture.BrokenCommand.Arm("kirik@example.com");

        var response = await fixture.CreateClient().PostAsJsonAsync("/api/public/orders", OrderBody(trip, "kirik@example.com"));

        // The pipeline's handler answers 500 with a trace the customer can quote ...
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));

        // ... and reports the exception itself, once, at Error level under its own category: that is what Sentry gets.
        var report = Assert.Single(fixture.Errors.Records, r => r.Category == UnhandledException);
        Assert.Equal(LogLevel.Error, report.Level);
        Assert.IsType<DbUpdateException>(report.Error);
    }

    /// <summary>A bookable trip from İstanbul to Ankara that leaves tomorrow.</summary>
    private async Task<TripSearchResult> BookableTripAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var from = await db.Cities.Where(c => c.Name == "İstanbul").Select(c => c.Id).SingleAsync();
        var to = await db.Cities.Where(c => c.Name == "Ankara").Select(c => c.Id).SingleAsync();
        var day = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1);

        var url = FormattableString.Invariant(
            $"/api/public/trips/search?fromCityId={from}&toCityId={to}&date={day:yyyy-MM-dd}&kg=1&desi=1");
        var trips = await fixture.CreateClient().GetFromJsonAsync<List<TripSearchResult>>(url);
        return trips!.First();
    }

    private static object OrderBody(TripSearchResult trip, string senderEmail) => new
    {
        tripId = trip.TripId,
        fromStopId = trip.FromStop.StopId,
        toStopId = trip.ToStop.StopId,
        cargo = new { kg = 1, desi = 1, description = "Koli" },
        sender = new { fullName = "Elif Yaman", phone = "5550000011", email = senderEmail },
        receiver = new { fullName = "Can Öztürk", phone = "5550000012" },
        payment = new { cardHolder = "Elif Yaman", cardNumber = "4242424242424242", expiry = "12/29", cvv = "123" },
        acceptances = new { kvkk = true, distanceSales = true, cargoTerms = true, measurementDifference = true },
    };
}
