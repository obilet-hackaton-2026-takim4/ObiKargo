using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Simulation;

namespace ObiKargo.Api.Tests;

/// <summary>A clock the tests move by hand. It only moves forward, so tests sharing the fixture never rewind each other.</summary>
public sealed class MutableTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public DateTime UtcNow => _now.UtcDateTime;

    public void AdvanceTo(DateTime utc)
    {
        var target = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
        if (target < _now)
        {
            throw new InvalidOperationException($"The test clock only moves forward ({_now:O} -> {target:O}).");
        }

        _now = target;
    }
}

/// <summary>Stands in for the A2 booking service: records every request and books nothing.</summary>
public sealed class RecordingBookingService : IOrderBookingService
{
    public ConcurrentQueue<BookingRequest> Requests { get; } = new();
    public bool Throw { get; set; }

    public Task<BookingResult> BookAsync(BookingRequest request, CancellationToken ct = default)
    {
        Requests.Enqueue(request);
        if (Throw)
        {
            throw new InvalidOperationException("Booking is broken in this test.");
        }

        return Task.FromResult(BookingResult.Failure(BookingError.NoCapacity));
    }
}

/// <summary>Own fixture: the simulation changes trip statuses, seats and orders across the whole database.</summary>
public class SimulationTests(SimulationTests.Fixture fixture) : IClassFixture<SimulationTests.Fixture>
{
    public sealed class Fixture : IAsyncLifetime
    {
        private readonly ApiFactory _root = new();

        public MutableTimeProvider Clock { get; } = new(TimeProvider.System.GetUtcNow());
        public RecordingBookingService Booking { get; } = new();
        public WebApplicationFactory<Program> Factory { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            await _root.InitializeAsync();
            // Same in-memory database as the root factory, with the clock and the booking service swapped.
            Factory = _root.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
                services.RemoveAll<IOrderBookingService>();
                services.AddSingleton<IOrderBookingService>(Booking);
            }));
        }

        public async Task DisposeAsync()
        {
            await Factory.DisposeAsync();
            await _root.DisposeAsync();
        }
    }

    private MutableTimeProvider Clock => fixture.Clock;

    private async Task TickAsync()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SimulationEngine>().RunTickAsync();
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>The first still-Scheduled trip departing after the given time.</summary>
    private Task<Trip> NextTripAsync(DateTime after, int minStops = 2) =>
        WithDbAsync(db => db.Trips.AsNoTracking()
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > after && t.Stops.Count >= minStops)
            .OrderBy(t => t.DepartureAt).ThenBy(t => t.Id)
            .FirstAsync());

    /// <summary>Writes an order the way A2 would (segment load included), optionally already accepted at the counter.</summary>
    private Task<int> CreateOrderAsync(
        Trip trip, int fromSequence, int toSequence, OrderStatus status, bool simulated, DateTime? acceptedAt = null) =>
        WithDbAsync(async db =>
        {
            const decimal kg = 7m, desi = 12m;
            var from = trip.Stops.Single(s => s.Sequence == fromSequence);
            var to = trip.Stops.Single(s => s.Sequence == toSequence);

            var segments = await db.TripSegments
                .Where(s => s.TripId == trip.Id && s.Sequence >= fromSequence && s.Sequence < toSequence)
                .ToListAsync();
            foreach (var segment in segments)
            {
                segment.CargoKg += kg;
                segment.CargoDesi += desi;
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
                IsSimulated = simulated,
                ReceiverFullName = "Deneme Alıcı",
                ReceiverPhone = "+90 555 000 00 01",
                Cargo = new Cargo { DeclaredKg = kg, DeclaredDesi = desi },
                CreatedAt = Clock.UtcNow,
            };
            order.Events.Add(new ShipmentEvent
            {
                Type = ShipmentEventType.OrderCreated, StationId = from.StationId, OccurredAt = Clock.UtcNow,
            });
            if (acceptedAt is { } accepted)
            {
                order.Cargo.ActualKg = kg;
                order.Cargo.ActualDesi = desi;
                order.Cargo.MeasuredAt = accepted;
                order.Events.Add(new ShipmentEvent
                {
                    Type = ShipmentEventType.AcceptedAtStation, StationId = from.StationId, OccurredAt = accepted,
                });
            }

            db.Orders.Add(order);
            await db.SaveChangesAsync();
            return order.Id;
        });

    private Task<Order> LoadOrderAsync(int orderId) =>
        WithDbAsync(db => db.Orders.AsNoTracking()
            .Include(o => o.Cargo)
            .Include(o => o.Events)
            .SingleAsync(o => o.Id == orderId));

    private static List<(ShipmentEventType Type, int? StationId, DateTime OccurredAt)> Journey(Order order) =>
        order.Events
            .Where(e => e.Type is not (ShipmentEventType.OrderCreated or ShipmentEventType.AcceptedAtStation))
            .OrderBy(e => e.OccurredAt).ThenBy(e => e.Id)
            .Select(e => (e.Type, e.StationId, e.OccurredAt))
            .ToList();

    [Fact]
    public async Task Seats_rise_but_never_exceed_the_seat_count_or_the_hold_capacity()
    {
        fixture.Booking.Throw = false;
        var trip = await NextTripAsync(Clock.UtcNow.AddHours(30), minStops: 3);
        Clock.AdvanceTo(trip.DepartureAt.AddHours(-24));
        var capacity = fixture.Factory.Services.GetRequiredService<IOptions<CapacityOptions>>().Value;

        // Leave room for less than one passenger's luggage on segment 0, and a full bus on segment 1.
        var model = trip.Bus.BusModel;
        var tight = trip.Segments.Single(s => s.Sequence == 0);
        var full = trip.Segments.Single(s => s.Sequence == 1);
        await WithDbAsync(async db =>
        {
            var segment = await db.TripSegments.SingleAsync(s => s.Id == tight.Id);
            segment.CargoKg = model.LuggageCapacityKg - segment.SoldSeats * capacity.PassengerLuggageKg - 10m;
            (await db.TripSegments.SingleAsync(s => s.Id == full.Id)).SoldSeats = model.SeatCount;
            return await db.SaveChangesAsync();
        });

        var now = Clock.UtcNow;
        var window = now.AddHours(72);
        var before = await WithDbAsync(db => db.TripSegments.AsNoTracking()
            .Where(s => s.Trip.Status == TripStatus.Scheduled && s.Trip.DepartureAt > now && s.Trip.DepartureAt <= window)
            .ToDictionaryAsync(s => s.Id, s => s.SoldSeats));
        Assert.NotEmpty(before);

        for (var i = 0; i < 15; i++)
        {
            await TickAsync();
        }

        var after = await WithDbAsync(db => db.TripSegments.AsNoTracking()
            .Include(s => s.Trip).ThenInclude(t => t.Bus).ThenInclude(b => b.BusModel)
            .Where(s => before.Keys.Contains(s.Id))
            .ToListAsync());

        foreach (var segment in after)
        {
            var busModel = segment.Trip.Bus.BusModel;
            Assert.True(segment.SoldSeats >= before[segment.Id], "Seats never decrease");
            Assert.True(segment.SoldSeats <= busModel.SeatCount, "Seats never exceed the bus");
            if (segment.SoldSeats > before[segment.Id])
            {
                // Raw formula on purpose: CapacityCalculator floors at zero and would hide an overbooking.
                Assert.True(busModel.LuggageCapacityKg - segment.SoldSeats * capacity.PassengerLuggageKg - segment.CargoKg >= 0m);
                Assert.True(busModel.LuggageCapacityDesi - segment.SoldSeats * capacity.PassengerLuggageDesi - segment.CargoDesi >= 0m);
            }
        }

        Assert.True(after.Sum(s => s.SoldSeats) > before.Values.Sum(), "Some seats were sold");
        Assert.Equal(before[tight.Id], after.Single(s => s.Id == tight.Id).SoldSeats);
        Assert.Equal(model.SeatCount, after.Single(s => s.Id == full.Id).SoldSeats);
    }

    [Fact]
    public async Task Trip_moves_from_scheduled_to_departed_to_completed_with_the_clock()
    {
        fixture.Booking.Throw = false;
        var trip = await NextTripAsync(Clock.UtcNow.AddHours(1));
        Task<TripStatus> StatusAsync() => WithDbAsync(db => db.Trips.Where(t => t.Id == trip.Id).Select(t => t.Status).SingleAsync());

        Clock.AdvanceTo(trip.DepartureAt.AddMinutes(-1));
        await TickAsync();
        Assert.Equal(TripStatus.Scheduled, await StatusAsync());

        Clock.AdvanceTo(trip.DepartureAt);
        await TickAsync();
        Assert.Equal(TripStatus.Departed, await StatusAsync());

        Clock.AdvanceTo(trip.ArrivalAt.AddMinutes(-1));
        await TickAsync();
        Assert.Equal(TripStatus.Departed, await StatusAsync());

        Clock.AdvanceTo(trip.ArrivalAt);
        await TickAsync();
        Assert.Equal(TripStatus.Completed, await StatusAsync());
    }

    [Fact]
    public async Task Accepted_order_gets_its_journey_events_at_the_stop_times_once()
    {
        fixture.Booking.Throw = false;
        var trip = await NextTripAsync(Clock.UtcNow.AddHours(3), minStops: 4);
        var boarding = trip.Stops.Single(s => s.Sequence == 1);
        var middle = trip.Stops.Single(s => s.Sequence == 2);
        var dropOff = trip.Stops.Single(s => s.Sequence == 3);
        var departure = boarding.DepartureAt!.Value;

        var orderId = await CreateOrderAsync(trip, 1, 3, OrderStatus.Accepted, simulated: false, acceptedAt: departure.AddHours(-2));

        Clock.AdvanceTo(departure.AddMinutes(-11));
        await TickAsync();
        var order = await LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Empty(Journey(order));

        Clock.AdvanceTo(departure.AddMinutes(-5));
        await TickAsync();
        order = await LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal([(ShipmentEventType.LoadedOnBus, (int?)boarding.StationId, departure.AddMinutes(-10))], Journey(order));

        Clock.AdvanceTo(departure);
        await TickAsync();
        order = await LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.InTransit, order.Status);
        Assert.Equal((ShipmentEventType.DepartedStop, (int?)boarding.StationId, departure), Journey(order)[^1]);

        Clock.AdvanceTo(dropOff.ArrivalAt!.Value);
        await TickAsync();
        await TickAsync();
        order = await LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.ReadyForPickup, order.Status);

        List<(ShipmentEventType, int?, DateTime)> expected =
        [
            (ShipmentEventType.LoadedOnBus, boarding.StationId, departure.AddMinutes(-10)),
            (ShipmentEventType.DepartedStop, boarding.StationId, departure),
            (ShipmentEventType.ArrivedAtStop, middle.StationId, middle.ArrivalAt!.Value),
            (ShipmentEventType.ArrivedAtStop, dropOff.StationId, dropOff.ArrivalAt!.Value),
            (ShipmentEventType.ReadyForPickup, dropOff.StationId, dropOff.ArrivalAt!.Value),
        ];
        Assert.Equal(expected, Journey(order));

        // Catching up: an order the job sees only after the trip arrived gets the very same events and times.
        Clock.AdvanceTo(trip.ArrivalAt.AddMinutes(30));
        var lateId = await CreateOrderAsync(trip, 1, 3, OrderStatus.Accepted, simulated: false, acceptedAt: departure.AddHours(-1));
        await TickAsync();
        await TickAsync();
        var late = await LoadOrderAsync(lateId);
        Assert.Equal(OrderStatus.ReadyForPickup, late.Status);
        Assert.Equal(expected, Journey(late));
        Assert.Equal(expected, Journey(await LoadOrderAsync(orderId)));
    }

    [Fact]
    public async Task A_late_simulated_order_is_never_accepted_before_it_was_created()
    {
        fixture.Booking.Throw = false;
        var trip = await NextTripAsync(Clock.UtcNow.AddHours(3));
        Clock.AdvanceTo(trip.DepartureAt.AddMinutes(-30));
        var orderId = await CreateOrderAsync(trip, 0, 1, OrderStatus.Paid, simulated: true);
        var createdAt = Clock.UtcNow;

        await TickAsync();

        var order = await LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Accepted, order.Status);
        var accepted = Assert.Single(order.Events, e => e.Type == ShipmentEventType.AcceptedAtStation);
        Assert.True(accepted.OccurredAt >= createdAt, $"Accepted at {accepted.OccurredAt:O}, created at {createdAt:O}");
    }

    [Fact]
    public async Task Simulated_paid_order_is_accepted_before_departure_and_delivered_but_a_real_one_is_not()
    {
        fixture.Booking.Throw = false;
        var trip = await NextTripAsync(Clock.UtcNow.AddHours(3));
        var departure = trip.DepartureAt;
        var simulatedId = await CreateOrderAsync(trip, 0, 1, OrderStatus.Paid, simulated: true);
        var realId = await CreateOrderAsync(trip, 0, 1, OrderStatus.Paid, simulated: false);
        var loadBefore = await WithDbAsync(db => db.TripSegments.AsNoTracking()
            .Where(s => s.TripId == trip.Id && s.Sequence == 0).Select(s => new { s.CargoKg, s.CargoDesi }).SingleAsync());

        Clock.AdvanceTo(departure.AddMinutes(-100));
        await TickAsync();
        Assert.Equal(OrderStatus.Paid, (await LoadOrderAsync(simulatedId)).Status);

        Clock.AdvanceTo(departure.AddMinutes(-80));
        await TickAsync();

        var simulated = await LoadOrderAsync(simulatedId);
        Assert.Equal(OrderStatus.Accepted, simulated.Status);
        Assert.Equal(simulated.Cargo.DeclaredKg, simulated.Cargo.ActualKg);
        Assert.Equal(simulated.Cargo.DeclaredDesi, simulated.Cargo.ActualDesi);
        Assert.Equal(0m, simulated.Cargo.PriceDifference);
        Assert.Equal(Clock.UtcNow, simulated.Cargo.MeasuredAt);
        var accepted = Assert.Single(simulated.Events, e => e.Type == ShipmentEventType.AcceptedAtStation);
        Assert.Equal(trip.Stops.Single(s => s.Sequence == 0).StationId, accepted.StationId);
        Assert.Equal(Clock.UtcNow, accepted.OccurredAt);

        var real = await LoadOrderAsync(realId);
        Assert.Equal(OrderStatus.Paid, real.Status);
        Assert.DoesNotContain(real.Events, e => e.Type == ShipmentEventType.AcceptedAtStation);

        var loadAfter = await WithDbAsync(db => db.TripSegments.AsNoTracking()
            .Where(s => s.TripId == trip.Id && s.Sequence == 0).Select(s => new { s.CargoKg, s.CargoDesi }).SingleAsync());
        Assert.Equal(loadBefore, loadAfter);

        // The real order stays Paid even after the bus left: only staff can accept it.
        var dropOff = trip.Stops.Single(s => s.Sequence == 1);
        Clock.AdvanceTo(dropOff.ArrivalAt!.Value);
        await TickAsync();
        Assert.Equal(OrderStatus.Paid, (await LoadOrderAsync(realId)).Status);
        Assert.Equal(OrderStatus.ReadyForPickup, (await LoadOrderAsync(simulatedId)).Status);

        // The simulated receiver picks it up two to six hours after arrival.
        Clock.AdvanceTo(dropOff.ArrivalAt!.Value.AddHours(6));
        await TickAsync();
        simulated = await LoadOrderAsync(simulatedId);
        Assert.Equal(OrderStatus.Delivered, simulated.Status);
        var delivered = Assert.Single(simulated.Events, e => e.Type == ShipmentEventType.Delivered);
        Assert.Equal(dropOff.StationId, delivered.StationId);
        Assert.InRange(delivered.OccurredAt, dropOff.ArrivalAt!.Value.AddHours(2), dropOff.ArrivalAt!.Value.AddHours(6));
    }

    [Fact]
    public async Task Simulated_orders_go_through_the_booking_service_with_a_valid_stop_pair()
    {
        fixture.Booking.Throw = false;
        fixture.Booking.Requests.Clear();
        var now = Clock.UtcNow;

        await TickAsync();

        var requests = fixture.Booking.Requests.ToList();
        Assert.Equal(2, requests.Count);
        foreach (var request in requests)
        {
            Assert.True(request.IsSimulated);
            Assert.Null(request.CardLast4);
            Assert.EndsWith("@example.com", request.SenderEmail);
            Assert.InRange(request.Kg, 1m, 30m);
            Assert.InRange(request.Desi, 1m, 40m);
            Assert.False(string.IsNullOrWhiteSpace(request.SenderFullName));
            Assert.False(string.IsNullOrWhiteSpace(request.ReceiverFullName));

            var trip = await WithDbAsync(db => db.Trips.AsNoTracking().Include(t => t.Stops).SingleAsync(t => t.Id == request.TripId));
            Assert.Equal(TripStatus.Scheduled, trip.Status);
            Assert.InRange(trip.DepartureAt, now.AddMinutes(5), now.AddHours(48));
            var from = Assert.Single(trip.Stops, s => s.Id == request.FromStopId);
            var to = Assert.Single(trip.Stops, s => s.Id == request.ToStopId);
            Assert.True(from.Sequence < to.Sequence);
        }
    }

    [Fact]
    public async Task A_failing_step_does_not_stop_the_steps_after_it()
    {
        fixture.Booking.Throw = true;
        fixture.Booking.Requests.Clear();
        try
        {
            var trip = await NextTripAsync(Clock.UtcNow.AddHours(3));
            var orderId = await CreateOrderAsync(trip, 0, 1, OrderStatus.Paid, simulated: true);
            Clock.AdvanceTo(trip.DepartureAt.AddMinutes(-60));

            await TickAsync();

            Assert.NotEmpty(fixture.Booking.Requests);
            Assert.Equal(OrderStatus.Accepted, (await LoadOrderAsync(orderId)).Status);
        }
        finally
        {
            fixture.Booking.Throw = false;
        }
    }

    [Fact]
    public async Task CreateRouteTrips_creates_one_trip_per_route_in_both_directions()
    {
        var knownIds = await WithDbAsync(db => db.Trips.Select(t => t.Id).ToListAsync());

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SimulationEngine>().CreateRouteTripsAsync();

        var created = await WithDbAsync(db => db.Trips.AsNoTracking()
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .Where(t => !knownIds.Contains(t.Id))
            .ToListAsync());
        Assert.Equal(SeedCatalog.Routes.Count * 2, created.Count);

        var activeCompanyIds = await WithDbAsync(db => db.Companies.AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => c.Id)
            .ToListAsync());
        var stationIdsByKey = await StationIdsByKeyAsync();

        // Every trip is a sound scheduled trip: one segment per leg, an active company, leaving after now.
        foreach (var trip in created)
        {
            Assert.True(trip.IsSimulated);
            Assert.Equal(TripStatus.Scheduled, trip.Status);
            Assert.True(trip.DepartureAt > Clock.UtcNow, $"Departure {trip.DepartureAt:O} is not after now {Clock.UtcNow:O}");
            Assert.Equal(trip.Stops.Count - 1, trip.Segments.Count);
            Assert.Contains(trip.CompanyId, activeCompanyIds);
        }

        // Every seed route gets exactly one trip in each direction.
        var expected = SeedCatalog.Routes
            .SelectMany(route => new[] { (Route: route.Key, Reversed: false), (Route: route.Key, Reversed: true) })
            .OrderBy(d => d.Route).ThenBy(d => d.Reversed);
        var actual = created
            .Select(trip => DirectionOf(trip, stationIdsByKey))
            .OrderBy(d => d.Route).ThenBy(d => d.Reversed);
        Assert.Equal(expected, actual);
    }

    /// <summary>Station id of every <see cref="SeedCatalog.Stations"/> key, read from the database.</summary>
    private Task<Dictionary<string, int>> StationIdsByKeyAsync() => WithDbAsync(async db =>
    {
        var stations = await db.Stations.AsNoTracking()
            .Select(s => new { s.Id, s.Name, District = s.District.Name, City = s.District.City.Name })
            .ToListAsync();
        return SeedCatalog.Stations.ToDictionary(
            seed => seed.Key,
            seed => stations.Single(s => s.City == seed.City && s.District == seed.District && s.Name == seed.Name).Id);
    });

    /// <summary>The seed route and direction a trip's stops walk, forward or reversed.</summary>
    private static (string Route, bool Reversed) DirectionOf(Trip trip, IReadOnlyDictionary<string, int> stationIdsByKey)
    {
        var stopIds = trip.Stops.OrderBy(s => s.Sequence).Select(s => s.StationId).ToList();
        foreach (var route in SeedCatalog.Routes)
        {
            var forward = route.Stops.Select(s => stationIdsByKey[s.StationKey]).ToList();
            if (forward.SequenceEqual(stopIds))
            {
                return (route.Key, false);
            }

            if (Enumerable.Reverse(forward).SequenceEqual(stopIds))
            {
                return (route.Key, true);
            }
        }

        throw new InvalidOperationException($"Trip {trip.Id} walks no seed route.");
    }

    [Fact]
    public async Task CreateRouteTrips_with_no_active_company_creates_nothing()
    {
        var before = await WithDbAsync(db => db.Trips.CountAsync());

        // Every company goes passive; their buses stay, so only company activity can block the trip.
        await WithDbAsync(db => db.Companies.ExecuteUpdateAsync(
            set => set.SetProperty(c => c.IsActive, false)));
        try
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SimulationEngine>().CreateRouteTripsAsync();

            Assert.Equal(before, await WithDbAsync(db => db.Trips.CountAsync()));
        }
        finally
        {
            // Put the demo world back the way the other tests expect it.
            await WithDbAsync(db => db.Companies.ExecuteUpdateAsync(
                set => set.SetProperty(c => c.IsActive, true)));
        }
    }
}
