using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The auto-cancel job: a paid order whose boarding stop departed more than the grace period ago is cancelled with
/// the shared cancel semantics (status, refund payment, event, released capacity); everything else is untouched.
/// Own fixture with a movable clock, exactly like the simulation tests: the hosted wrapper is disabled and the
/// engine runs directly.
/// </summary>
public class OrderAutoCancelTests(OrderAutoCancelTests.Fixture fixture) : IClassFixture<OrderAutoCancelTests.Fixture>
{
    private const decimal ParcelKg = 7m;
    private const decimal ParcelDesi = 12m;
    private const decimal Total = 148m;

    public sealed class Fixture : IAsyncLifetime
    {
        private readonly ApiFactory _root = new();

        public MutableTimeProvider Clock { get; } = new(TimeProvider.System.GetUtcNow());
        public WebApplicationFactory<Program> Factory { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            await _root.InitializeAsync();
            // Same in-memory database as the root factory, with the clock swapped.
            Factory = _root.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
            }));
        }

        public async Task DisposeAsync()
        {
            await Factory.DisposeAsync();
            await _root.DisposeAsync();
        }
    }

    private MutableTimeProvider Clock => fixture.Clock;

    private async Task RunAsync()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrderAutoCancelEngine>().RunAsync();
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>The first still-Scheduled trip departing after the given time, with room for a stop 0 -> stop 2 parcel.</summary>
    private Task<Trip> NextTripAsync(DateTime after) =>
        WithDbAsync(db => db.Trips.AsNoTracking()
            .Include(t => t.Stops)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > after && t.Stops.Count >= 3)
            .OrderBy(t => t.DepartureAt).ThenBy(t => t.Id)
            .FirstAsync());

    /// <summary>
    /// An order row written directly (segment load included), boarding at stop 0 and getting off at stop 2 like a
    /// real booking would leave behind: charged total, charge payment and the OrderCreated event.
    /// </summary>
    private Task<int> CreateOrderAsync(Trip trip, OrderStatus status) =>
        WithDbAsync(async db =>
        {
            var from = trip.Stops.Single(s => s.Sequence == 0);
            var to = trip.Stops.Single(s => s.Sequence == 2);

            var segments = await db.TripSegments
                .Where(s => s.TripId == trip.Id && s.Sequence >= 0 && s.Sequence < 2)
                .ToListAsync();
            foreach (var segment in segments)
            {
                segment.CargoKg += ParcelKg;
                segment.CargoDesi += ParcelDesi;
            }

            var order = new Order
            {
                TrackingNumber = $"OBK{Random.Shared.NextInt64(1_000_000_000, 9_999_999_999)}",
                Customer = new Customer { FullName = "Deneme Gönderen", Phone = "+90 555 000 00 00", Email = "deneme@example.com" },
                CompanyId = trip.CompanyId,
                TripId = trip.Id,
                FromStopId = from.Id,
                ToStopId = to.Id,
                Status = status,
                ReceiverFullName = "Deneme Alıcı",
                ReceiverPhone = "+90 555 000 00 01",
                DeclaredPrice = Total,
                TotalPrice = Total,
                TariffBaseFee = 60m,
                TariffPricePerUnit = 4.5m,
                TariffPricePerUnitKm = 0.012m,
                DistanceKm = to.DistanceFromStartKm - from.DistanceFromStartKm,
                KvkkAcceptedAt = Clock.UtcNow,
                TermsAcceptedAt = Clock.UtcNow,
                CreatedAt = Clock.UtcNow,
                Cargo = new Cargo { DeclaredKg = ParcelKg, DeclaredDesi = ParcelDesi },
                Payments =
                [
                    new Payment
                    {
                        Type = PaymentType.Charge,
                        Status = PaymentStatus.Succeeded,
                        Amount = Total,
                        CardLast4 = "4242",
                        CreatedAt = Clock.UtcNow,
                    },
                ],
                Events =
                [
                    new ShipmentEvent
                    {
                        Type = ShipmentEventType.OrderCreated, StationId = from.StationId, OccurredAt = Clock.UtcNow,
                    },
                ],
            };
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            return order.Id;
        });

    private Task<Order> LoadOrderAsync(int orderId) =>
        WithDbAsync(db => db.Orders.AsNoTracking()
            .Include(o => o.Events)
            .Include(o => o.Payments)
            .Include(o => o.FromStop)
            .SingleAsync(o => o.Id == orderId));

    /// <summary>Cargo booked on segments 0 and 1 of the trip, the journey a stop 0 -> stop 2 parcel occupies.</summary>
    private Task<Dictionary<int, (decimal Kg, decimal Desi)>> LoadsAsync(int tripId) =>
        WithDbAsync(db => db.TripSegments.AsNoTracking()
            .Where(s => s.TripId == tripId && s.Sequence < 2)
            .ToDictionaryAsync(s => s.Sequence, s => (s.CargoKg, s.CargoDesi)));

    [Fact]
    public async Task An_overdue_paid_order_is_cancelled_with_refund_event_and_released_capacity()
    {
        var trip = await NextTripAsync(Clock.UtcNow.AddMinutes(30));
        var before = await LoadsAsync(trip.Id);
        var orderId = await CreateOrderAsync(trip, OrderStatus.Paid);
        var boarding = trip.Stops.Single(s => s.Sequence == 0);

        // The bus left 90 minutes ago; the grace period is 60.
        Clock.AdvanceTo(boarding.DepartureAt!.Value.AddMinutes(90));
        await RunAsync();

        var order = await LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Cancelled, order.Status);

        // The dummy refund goes back to the card charged at checkout, for the whole total.
        var refund = Assert.Single(order.Payments, p => p.Type == PaymentType.Refund);
        Assert.Equal(PaymentStatus.Succeeded, refund.Status);
        Assert.Equal(Total, refund.Amount);
        Assert.Equal("4242", refund.CardLast4);

        // One Cancelled event at the boarding station, saying why.
        var cancelled = Assert.Single(order.Events, e => e.Type == ShipmentEventType.Cancelled);
        Assert.Equal(order.FromStop.StationId, cancelled.StationId);
        Assert.Contains("otomatik iptal", cancelled.Note);

        // The reserved capacity is free again.
        var after = await LoadsAsync(trip.Id);
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task A_paid_order_departing_in_the_future_is_untouched()
    {
        // The overdue sibling proves the run really cancelled something this time.
        var overdue = await NextTripAsync(Clock.UtcNow.AddMinutes(30));
        var overdueId = await CreateOrderAsync(overdue, OrderStatus.Paid);
        var future = await NextTripAsync(overdue.DepartureAt.AddHours(6));
        var before = await LoadsAsync(future.Id);
        var futureId = await CreateOrderAsync(future, OrderStatus.Paid);
        Assert.NotEqual(overdue.Id, future.Id);

        var boarding = overdue.Stops.Single(s => s.Sequence == 0);
        Clock.AdvanceTo(boarding.DepartureAt!.Value.AddMinutes(90));
        await RunAsync();

        Assert.Equal(OrderStatus.Cancelled, (await LoadOrderAsync(overdueId)).Status);

        // The future order keeps its place on the bus, its payment and its single event.
        var order = await LoadOrderAsync(futureId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.DoesNotContain(order.Payments, p => p.Type == PaymentType.Refund);
        Assert.DoesNotContain(order.Events, e => e.Type == ShipmentEventType.Cancelled);
        var after = await LoadsAsync(future.Id);
        Assert.Equal(
            before.ToDictionary(p => p.Key, p => (p.Value.Kg + ParcelKg, p.Value.Desi + ParcelDesi)),
            after);
    }

    [Fact]
    public async Task An_accepted_order_on_a_departed_trip_is_untouched()
    {
        var trip = await NextTripAsync(Clock.UtcNow.AddMinutes(30));
        var before = await LoadsAsync(trip.Id);
        var paidId = await CreateOrderAsync(trip, OrderStatus.Paid);
        var acceptedId = await CreateOrderAsync(trip, OrderStatus.Accepted);

        var boarding = trip.Stops.Single(s => s.Sequence == 0);
        Clock.AdvanceTo(boarding.DepartureAt!.Value.AddMinutes(90));
        await RunAsync();

        // The station already took the accepted parcel in: it travels with the bus, late or not.
        var order = await LoadOrderAsync(acceptedId);
        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.DoesNotContain(order.Payments, p => p.Type == PaymentType.Refund);
        Assert.DoesNotContain(order.Events, e => e.Type == ShipmentEventType.Cancelled);

        // The paid sibling was cancelled and only the accepted order's load is left on the bus.
        Assert.Equal(OrderStatus.Cancelled, (await LoadOrderAsync(paidId)).Status);
        var after = await LoadsAsync(trip.Id);
        Assert.Equal(
            before.ToDictionary(p => p.Key, p => (p.Value.Kg + ParcelKg, p.Value.Desi + ParcelDesi)),
            after);
    }
}
