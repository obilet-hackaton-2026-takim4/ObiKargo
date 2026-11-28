using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>
/// Runs the test only when the environment variable <see cref="ConnectionStringVariable"/> names a SQL Server the
/// tests may write to (the CI job api-sqlserver sets one). Without it the test is reported as skipped, so the usual
/// <c>dotnet test</c> needs no database.
/// </summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string ConnectionStringVariable = "SQLSERVER_TEST_CONNECTION";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionStringVariable)))
        {
            Skip = $"Needs a SQL Server: set {ConnectionStringVariable}.";
        }
    }
}

/// <summary>
/// Makes the two racing bookings reach SaveChanges together: after <see cref="Arm"/>, the first two calls wait for
/// each other, so both have read the same segment load and passed the capacity check before either of them writes.
/// Every later call (a retry) passes straight through.
/// </summary>
public sealed class SaveChangesGate : SaveChangesInterceptor
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private TaskCompletionSource _bothArrived = NewSignal();
    private int _arrivals = -1;

    public void Arm()
    {
        _bothArrived = NewSignal();
        Volatile.Write(ref _arrivals, 0);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _arrivals) < 0)
        {
            return result;
        }

        var arrival = Interlocked.Increment(ref _arrivals);
        if (arrival <= 2)
        {
            if (arrival == 2)
            {
                _bothArrived.TrySetResult();
            }

            try
            {
                await _bothArrived.Task.WaitAsync(Timeout, cancellationToken);
            }
            catch (TimeoutException ex)
            {
                throw new TimeoutException("The second booking never reached SaveChanges; it must have failed before.", ex);
            }
        }

        return result;
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}

/// <summary>
/// The real host (Program.cs) with the context on SQL Server exactly as Program.cs configures it: the rowversion
/// token is on and transient failures are retried. TestSupport points the context at SQLite instead.
/// </summary>
public sealed class SqlServerFactory(string connectionString, SaveChangesGate gate, TrackingNumberCollision collision)
    : ApiFactory
{
    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<DbContextOptions<AppDbContext>>();
        services.RemoveAll<AppDbContext>();
        services.AddDbContext<AppDbContext>(options => options
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .AddInterceptors(gate, collision));
    }
}

/// <summary>
/// The booking flow on the real engine. Every other test runs on SQLite with the rowversion token switched off
/// (TestSupport), so "two orders cannot take the last place" is only proven here, where
/// <c>TripSegment.RowVersion</c> is a real rowversion. Opt-in: <see cref="SqlServerFactAttribute"/>.
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class SqlServerBookingConcurrencyTests(SqlServerBookingConcurrencyTests.Fixture fixture)
    : IClassFixture<SqlServerBookingConcurrencyTests.Fixture>
{
    /// <summary>How many times the race runs, each time on a trip with room for exactly one more parcel.</summary>
    private const int Iterations = 5;

    public sealed class Fixture : IAsyncLifetime
    {
        public SaveChangesGate Gate { get; } = new();

        public TrackingNumberCollision Collision { get; } = new();

        /// <summary>
        /// Null when the connection string is missing, which is also when the tests are skipped.
        /// </summary>
        public SqlServerFactory? Factory { get; private set; }

        public async Task InitializeAsync()
        {
            var connectionString = Environment.GetEnvironmentVariable(SqlServerFactAttribute.ConnectionStringVariable);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return;
            }

            // EnsureCreated makes the database too when it is missing (through master); the seeder is idempotent.
            var factory = new SqlServerFactory(connectionString, Gate, Collision);
            await factory.InitializeAsync();
            Factory = factory;
        }

        public async Task DisposeAsync()
        {
            if (Factory is not null)
            {
                await Factory.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// The SQL Server host. There is none only when the connection string is missing, i.e. when the tests are skipped.
    /// </summary>
    private SqlServerFactory Factory => fixture.Factory
        ?? throw new InvalidOperationException($"No SQL Server host: {SqlServerFactAttribute.ConnectionStringVariable} is not set.");

    [SqlServerFact]
    public async Task Two_bookings_for_the_last_place_let_exactly_one_through()
    {
        List<TripJourney> journeys;
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Guards for the meaning of this test: the real engine, and the rowversion token switched on.
            Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", db.Database.ProviderName);
            Assert.True(
                db.Model.FindEntityType(typeof(TripSegment))!.FindProperty(nameof(TripSegment.RowVersion))!.IsConcurrencyToken,
                "TripSegment.RowVersion must be a concurrency token here; TestSupport switches it off for SQLite.");

            journeys = await BookingTestHelpers.FreshJourneysAsync(db, CapacityOptions(scope.ServiceProvider), Iterations);
        }

        for (var i = 0; i < journeys.Count; i++)
        {
            await LeaveRoomForExactlyOneParcelAsync(journeys[i]);
            await AssertLastPlaceGoesToOneBookingAsync(journeys[i], i);
        }
    }

    /// <summary>
    /// The SQL Server side of the detection: the unique index answers with error 2601 or 2627.
    /// </summary>
    [SqlServerFact]
    public async Task A_number_taken_by_a_concurrent_booking_is_retried_with_a_new_one() =>
        await BookingTestHelpers.AssertTakenNumberIsRetriedAsync(Factory.Services, fixture.Collision);

    /// <summary>
    /// Puts cargo on the journey's segments until exactly one test parcel fits on each of them: both bookings pass
    /// the capacity check, so only the rowversion can keep the second one out.
    /// </summary>
    private async Task LeaveRoomForExactlyOneParcelAsync(TripJourney journey)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var options = CapacityOptions(scope.ServiceProvider);
        var trip = await db.Trips
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .SingleAsync(t => t.Id == journey.Trip.Id);
        var model = trip.Bus.BusModel;
        var journeySegmentIds = journey.Segments.Select(s => s.Id).ToHashSet();

        // The tracked rows of this context, not the detached ones the journey was built from.
        foreach (var segment in trip.Segments.Where(s => journeySegmentIds.Contains(s.Id)))
        {
            var free = CapacityCalculator.FreeOnSegment(
                model.LuggageCapacityKg, model.LuggageCapacityDesi,
                new SegmentLoad(segment.SoldSeats, segment.CargoKg, segment.CargoDesi), options);
            segment.CargoKg += free.Kg - BookingTestHelpers.ParcelKg;
            segment.CargoDesi += free.Desi - BookingTestHelpers.ParcelDesi;
        }

        await db.SaveChangesAsync();

        // The real calculator, on the load as stored: room for the parcel and nothing beyond it.
        var stored = await BookingTestHelpers.LoadsAsync(db, trip.Id);
        var left = CapacityCalculator.FreeOnJourney(
            model.LuggageCapacityKg, model.LuggageCapacityDesi,
            journey.Segments.Select(s => new SegmentLoad(s.SoldSeats, stored[s.Sequence].Kg, stored[s.Sequence].Desi)), options);
        Assert.True(
            left.CanFit(BookingTestHelpers.ParcelKg, BookingTestHelpers.ParcelDesi)
            && !left.CanFit(BookingTestHelpers.ParcelKg + 0.01m, BookingTestHelpers.ParcelDesi)
            && !left.CanFit(BookingTestHelpers.ParcelKg, BookingTestHelpers.ParcelDesi + 0.01m),
            $"Trip {trip.Id}: {left.Kg} kg / {left.Desi} desi are free; expected exactly one parcel.");
    }

    /// <summary>
    /// Two scopes book the last place at the same time: one order, one parcel on the segments, the other booking refused.
    /// </summary>
    private async Task AssertLastPlaceGoesToOneBookingAsync(TripJourney journey, int iteration)
    {
        int ordersBefore;
        Dictionary<int, (decimal Kg, decimal Desi)> before;
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ordersBefore = await db.Orders.CountAsync(o => o.TripId == journey.Trip.Id);
            before = await BookingTestHelpers.LoadsAsync(db, journey.Trip.Id);
        }

        await using var first = Factory.Services.CreateAsyncScope();
        await using var second = Factory.Services.CreateAsyncScope();
        var request = BookingTestHelpers.Request(journey, "Yarışan Gönderen");
        fixture.Gate.Arm();

        var results = await Task.WhenAll(
            first.ServiceProvider.GetRequiredService<IOrderBookingService>().BookAsync(request),
            second.ServiceProvider.GetRequiredService<IOrderBookingService>().BookAsync(request));

        var context = $"Iteration {iteration}, trip {journey.Trip.Id}: {string.Join(" | ", results.Select(Describe))}";
        if (results.Count(r => r.Succeeded) != 1)
        {
            Assert.Fail($"{context}; expected exactly one booking to succeed.");
        }

        var winner = results.Single(r => r.Succeeded);
        Assert.True(results.Single(r => !r.Succeeded).Error == BookingError.NoCapacity,
            $"{context}; expected the refused booking to answer NoCapacity.");

        await using var verify = Factory.Services.CreateAsyncScope();
        var orders = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(
            await orders.Orders.AsNoTracking().AnyAsync(o => o.Id == winner.Confirmation!.OrderId && o.TripId == journey.Trip.Id),
            $"{context}; the successful booking left no order on the trip.");
        Assert.True(
            await orders.Orders.CountAsync(o => o.TripId == journey.Trip.Id) == ordersBefore + 1,
            $"{context}; expected exactly one order more on the trip.");
        BookingTestHelpers.AssertOneParcelMore(journey, before, await BookingTestHelpers.LoadsAsync(orders, journey.Trip.Id), context);
    }

    private static CapacityOptions CapacityOptions(IServiceProvider services) =>
        services.GetRequiredService<IOptions<CapacityOptions>>().Value;

    private static string Describe(BookingResult result) =>
        result.Succeeded ? $"Success {result.Confirmation!.TrackingNumber}" : $"Failure {result.Error}";
}
