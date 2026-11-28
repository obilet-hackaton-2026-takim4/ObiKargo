using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;

namespace ObiKargo.Api.Tests;

/// <summary>
/// Simulates a second booking that took a tracking number after ours was picked: the first SaveChanges of the
/// chosen context stores its new order under the taken number. One shot, so the retry keeps the number it picks.
/// The collision tests of both engines register it on the context options.
/// </summary>
public sealed class TrackingNumberCollision : SaveChangesInterceptor
{
    private DbContext? _target;
    private string _takenNumber = string.Empty;

    /// <summary>True once a number was replaced, i.e. the database really saw the duplicate.</summary>
    public bool Fired { get; private set; }

    public void Arm(DbContext target, string takenNumber)
    {
        _target = target;
        _takenNumber = takenNumber;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!ReferenceEquals(eventData.Context, _target))
        {
            return ValueTask.FromResult(result);
        }

        _target = null;
        Fired = true;
        var order = eventData.Context!.ChangeTracker.Entries<Order>().Single(e => e.State == EntityState.Added).Entity;
        order.TrackingNumber = _takenNumber;
        return ValueTask.FromResult(result);
    }
}

/// <summary>
/// A tracking number is picked behind a pre-check; the unique index on <c>Order.TrackingNumber</c> is the final
/// guard. When two bookings pick the same number at the same instant, the database rejects the second insert and the
/// booking must come back with a new number instead of failing.
/// </summary>
public sealed class TrackingNumberCollisionTests(TrackingNumberCollisionTests.Fixture fixture)
    : IClassFixture<TrackingNumberCollisionTests.Fixture>
{
    public sealed class Fixture : IAsyncLifetime
    {
        private readonly CollisionFactory _factory = new();

        public IServiceProvider Services => _factory.Services;

        public TrackingNumberCollision Collision => _factory.Collision;

        public Task InitializeAsync() => _factory.InitializeAsync();

        public Task DisposeAsync() => _factory.DisposeAsync();
    }

    /// <summary>The shared test host, with the collision interceptor added to the context options.</summary>
    private sealed class CollisionFactory : ApiFactory
    {
        public TrackingNumberCollision Collision { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            // TestSupport registers one options object for SQLite; rebuild it with the interceptor added.
            var sqlite = (DbContextOptions<AppDbContext>)services
                .Single(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)).ImplementationInstance!;
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddSingleton(new DbContextOptionsBuilder<AppDbContext>(sqlite).AddInterceptors(Collision).Options);
        }
    }

    /// <summary>The SQLite error of the unique index (19) is the one the usual test database produces.</summary>
    [Fact]
    public async Task A_number_taken_by_a_concurrent_booking_is_retried_with_a_new_one() =>
        await BookingTestHelpers.AssertTakenNumberIsRetriedAsync(fixture.Services, fixture.Collision);
}

/// <summary>
/// The detection by hand for the SQLite error codes. The SQL Server error numbers are exercised for real by
/// <c>SqlServerBookingConcurrencyTests</c> (CI job api-sqlserver).
/// </summary>
public sealed class UniqueViolationDetectionTests
{
    private const string UniqueConstraintFailed = "SQLite Error 19: 'UNIQUE constraint failed: Orders.TrackingNumber'.";

    private static DbUpdateException UpdateFailedWith(Exception inner) =>
        new("An error occurred while saving the entity changes. See the inner exception for details.", inner);

    [Theory]
    [InlineData(1555)] // SQLITE_CONSTRAINT_PRIMARYKEY
    [InlineData(2067)] // SQLITE_CONSTRAINT_UNIQUE
    public void A_sqlite_unique_violation_is_detected(int extendedErrorCode)
    {
        var violation = new SqliteException(UniqueConstraintFailed, 19, extendedErrorCode);

        Assert.True(OrderBookingService.IsUniqueViolation(UpdateFailedWith(violation)));
    }

    [Theory]
    [InlineData(5)]  // SQLITE_BUSY: database is locked
    [InlineData(9)]  // SQLITE_INTERRUPT: operation aborted
    [InlineData(11)] // SQLITE_CORRUPT: database disk image is malformed
    public void Any_other_sqlite_error_is_left_alone(int errorCode)
    {
        var other = new SqliteException($"SQLite Error {errorCode}.", errorCode, errorCode);

        Assert.False(OrderBookingService.IsUniqueViolation(UpdateFailedWith(other)));
    }

    [Fact]
    public void A_unique_violation_wrapped_in_another_exception_is_detected()
    {
        var wrapped = new InvalidOperationException("Wrapped by the provider.", new SqliteException(UniqueConstraintFailed, 19, 2067));

        Assert.True(OrderBookingService.IsUniqueViolation(UpdateFailedWith(wrapped)));
    }

    [Fact]
    public void A_failure_without_a_database_error_is_left_alone()
    {
        Assert.False(OrderBookingService.IsUniqueViolation(new DbUpdateException("No inner exception.")));
        Assert.False(OrderBookingService.IsUniqueViolation(UpdateFailedWith(new InvalidOperationException("Not a database error."))));
    }
}
