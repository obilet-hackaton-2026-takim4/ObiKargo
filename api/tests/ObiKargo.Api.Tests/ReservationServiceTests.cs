using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;

namespace ObiKargo.Api.Tests;

/// <summary>Own fixture: these tests change segment loads and must not affect the search tests.</summary>
public class ReservationServiceTests(ReservationServiceTests.Fixture fixture) : IClassFixture<ReservationServiceTests.Fixture>
{
    public sealed class Fixture : IAsyncLifetime
    {
        public ApiFactory Factory { get; } = new();
        public Task InitializeAsync() => Factory.InitializeAsync();
        public Task DisposeAsync() => Factory.DisposeAsync();
    }

    /// <summary>Puts an order for stops 1 -> 3 (segments 1 and 2) on a trip with at least four stops, the way A2 will.</summary>
    private async Task<(int OrderId, int TripId)> CreateOrderAsync(decimal kg, decimal desi)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var trip = await db.Trips
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .Where(t => t.Stops.Count >= 4)
            .OrderBy(t => t.Id)
            .Skip(Random.Shared.Next(0, 20))
            .FirstAsync();
        var from = trip.Stops.Single(s => s.Sequence == 1);
        var to = trip.Stops.Single(s => s.Sequence == 3);

        foreach (var segment in trip.Segments.Where(s => s.Sequence is 1 or 2))
        {
            segment.CargoKg += kg;
            segment.CargoDesi += desi;
        }

        var order = new Order
        {
            TrackingNumber = $"OBK{Random.Shared.NextInt64(1_000_000_000, 9_999_999_999)}",
            Customer = new Customer { FullName = "Test Gönderen", Phone = "+90 555 000 00 00", Email = "test@example.com" },
            CompanyId = trip.CompanyId,
            TripId = trip.Id,
            FromStopId = from.Id,
            ToStopId = to.Id,
            Status = OrderStatus.Paid,
            ReceiverFullName = "Test Alıcı",
            ReceiverPhone = "+90 555 000 00 01",
            Cargo = new Cargo { DeclaredKg = kg, DeclaredDesi = desi },
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return (order.Id, trip.Id);
    }

    private async Task<Dictionary<int, (decimal Kg, decimal Desi)>> LoadsAsync(int tripId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TripSegments.AsNoTracking()
            .Where(s => s.TripId == tripId)
            .ToDictionaryAsync(s => s.Sequence, s => (s.CargoKg, s.CargoDesi));
    }

    private async Task RunAsync(Func<IReservationService, AppDbContext, Task> action)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await action(scope.ServiceProvider.GetRequiredService<IReservationService>(), db);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Measurement_moves_the_load_on_the_journey_segments_only()
    {
        var (orderId, tripId) = await CreateOrderAsync(10m, 20m);
        var before = await LoadsAsync(tripId);

        await RunAsync((reservations, _) => reservations.ApplyMeasurementAsync(orderId, 14m, 15m));

        var after = await LoadsAsync(tripId);
        Assert.Equal(before[0], after[0]);
        Assert.Equal((before[1].Kg + 4m, before[1].Desi - 5m), after[1]);
        Assert.Equal((before[2].Kg + 4m, before[2].Desi - 5m), after[2]);
        foreach (var sequence in after.Keys.Where(k => k > 2))
        {
            Assert.Equal(before[sequence], after[sequence]);
        }
    }

    [Fact]
    public async Task Measurement_sets_the_actual_values_and_a_second_measurement_shifts_from_the_first()
    {
        var (orderId, tripId) = await CreateOrderAsync(10m, 10m);
        var before = await LoadsAsync(tripId);

        await RunAsync((reservations, _) => reservations.ApplyMeasurementAsync(orderId, 30m, 10m));
        await RunAsync((reservations, _) => reservations.ApplyMeasurementAsync(orderId, 12m, 10m));

        var after = await LoadsAsync(tripId);
        Assert.Equal(before[1].Kg + 2m, after[1].Kg);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var cargo = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Cargos.SingleAsync(c => c.OrderId == orderId);
        Assert.Equal(12m, cargo.ActualKg);
        Assert.Equal(10m, cargo.ActualDesi);
    }

    [Fact]
    public async Task Measurement_above_the_free_capacity_is_applied_anyway()
    {
        var (orderId, tripId) = await CreateOrderAsync(5m, 5m);
        var before = await LoadsAsync(tripId);

        await RunAsync((reservations, _) => reservations.ApplyMeasurementAsync(orderId, 5005m, 5m));

        Assert.Equal(before[1].Kg + 5000m, (await LoadsAsync(tripId))[1].Kg);
    }

    [Fact]
    public async Task Release_frees_the_load_once()
    {
        var (orderId, tripId) = await CreateOrderAsync(8m, 9m);
        var before = await LoadsAsync(tripId);

        await RunAsync(async (reservations, db) =>
        {
            await reservations.ReleaseAsync(orderId);
            (await db.Orders.SingleAsync(o => o.Id == orderId)).Status = OrderStatus.Cancelled;
        });
        await RunAsync((reservations, _) => reservations.ReleaseAsync(orderId));

        var after = await LoadsAsync(tripId);
        Assert.Equal((before[1].Kg - 8m, before[1].Desi - 9m), after[1]);
        Assert.Equal((before[2].Kg - 8m, before[2].Desi - 9m), after[2]);
    }

    [Fact]
    public async Task Unknown_order_throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            RunAsync((reservations, _) => reservations.ApplyMeasurementAsync(int.MaxValue, 1m, 1m)));
    }
}
