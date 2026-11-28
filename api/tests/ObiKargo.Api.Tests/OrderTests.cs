using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Domain.Pricing;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>Booking (A2) through <c>POST /api/public/orders</c>. Own fixture: these tests change segment loads.</summary>
public class OrderTests(OrderTests.Fixture fixture) : IClassFixture<OrderTests.Fixture>
{
    public sealed class Fixture : IAsyncLifetime
    {
        public ApiFactory Factory { get; } = new();
        public Task InitializeAsync() => Factory.InitializeAsync();
        public Task DisposeAsync() => Factory.DisposeAsync();
    }

    private const string Card = "4111-1111 1111 1234";

    /// <summary>A journey from stop 1 to stop 3 (segments 1 and 2) on a scheduled trip departing tomorrow.</summary>
    private sealed record Journey(int TripId, int CompanyId, int FromStopId, int ToStopId, int DistanceKm);

    /// <param name="index">Different tests take different trips so the ones that change a trip do not affect the others.</param>
    private async Task<Journey> TomorrowJourneyAsync(int index)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<CapacityOptions>>().Value;

        var tomorrow = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1);
        var (start, end) = IstanbulTime.DayRangeUtc(tomorrow);
        var trips = await db.Trips.AsNoTracking()
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt >= start && t.DepartureAt < end && t.Stops.Count >= 4)
            .OrderBy(t => t.Id)
            .ToListAsync();

        // Prefer trips with room for the small test parcels.
        var journeys = trips
            .Select(t => TripJourney.Create(t, t.Stops.Single(s => s.Sequence == 1), t.Stops.Single(s => s.Sequence == 3))!)
            .Where(j => j.FreeCapacity(options).CanFit(20m, 20m))
            .ToList();
        Assert.True(journeys.Count > index, "The seed has too few bookable trips for tomorrow.");

        var journey = journeys[index];
        return new Journey(journey.Trip.Id, journey.Trip.CompanyId, journey.From.Id, journey.To.Id, journey.DistanceKm);
    }

    /// <param name="measurementDifference">
    /// Null leaves <c>measurementDifference</c> out of the request, as a client that predates the consent does.
    /// </param>
    private static object Body(
        int tripId, int fromStopId, int toStopId, decimal kg, decimal desi, string cardNumber = Card, bool cargoTerms = true,
        bool? measurementDifference = true) => new
    {
        tripId,
        fromStopId,
        toStopId,
        cargo = new { kg, desi, description = "Kitap kolisi" },
        sender = new { fullName = "Deniz Aksoy", phone = "5550000001", email = "deniz@example.com" },
        receiver = new { fullName = "Mert Kaplan", phone = "5550000002" },
        payment = new { cardHolder = "Deniz Aksoy", cardNumber, expiry = "12/29", cvv = "123" },
        acceptances = measurementDifference is { } accepted
            ? new { kvkk = true, distanceSales = true, cargoTerms, measurementDifference = accepted }
            : (object)new { kvkk = true, distanceSales = true, cargoTerms },
    };

    private Task<HttpResponseMessage> PostAsync(object body) =>
        fixture.Factory.CreateClient().PostAsJsonAsync("/api/public/orders", body);

    private async Task<Dictionary<int, (decimal Kg, decimal Desi)>> LoadsAsync(int tripId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TripSegments.AsNoTracking()
            .Where(s => s.TripId == tripId)
            .ToDictionaryAsync(s => s.Sequence, s => (s.CargoKg, s.CargoDesi));
    }

    private async Task<(int Customers, int Orders, int Cargos, int Payments, int Events)> RowCountsAsync()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Customers.CountAsync(), await db.Orders.CountAsync(), await db.Cargos.CountAsync(),
            await db.Payments.CountAsync(), await db.ShipmentEvents.CountAsync());
    }

    private async Task ChangeTripAsync(int tripId, Action<Trip> change)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        change(await db.Trips.Include(t => t.Stops).SingleAsync(t => t.Id == tripId));
        await db.SaveChangesAsync();
    }

    /// <summary>Books cargo on segment 2 (the journey's last one) directly so exactly <paramref name="freeKg"/> stays free there.</summary>
    private async Task LeaveFreeKgOnLastSegmentAsync(int tripId, decimal freeKg)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<CapacityOptions>>().Value;
        var trip = await db.Trips.Include(t => t.Segments).Include(t => t.Bus).ThenInclude(b => b.BusModel).SingleAsync(t => t.Id == tripId);
        var segment = trip.Segments.Single(s => s.Sequence == 2);
        var free = CapacityCalculator.FreeOnSegment(trip.Bus.BusModel.LuggageCapacityKg, trip.Bus.BusModel.LuggageCapacityDesi,
            new SegmentLoad(segment.SoldSeats, segment.CargoKg, segment.CargoDesi), options);
        segment.CargoKg += free.Kg - freeKg;
        await db.SaveChangesAsync();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task AssertValidationErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await JsonAsync(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), $"Expected a validation error on '{field}', got {errors}.");
    }

    [Fact]
    public async Task Booking_writes_the_order_and_reserves_the_journey_segments_only()
    {
        var journey = await TomorrowJourneyAsync(0);
        var before = await LoadsAsync(journey.TripId);

        var response = await PostAsync(Body(journey.TripId, journey.FromStopId, journey.ToStopId, 6m, 9.5m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = await response.Content.ReadFromJsonAsync<OrderConfirmation>();
        Assert.NotNull(confirmation);
        Assert.Matches(@"^OBK\d{10}$", confirmation.TrackingNumber);
        Assert.StartsWith($"OBK{IstanbulTime.LocalDate(DateTime.UtcNow):yyMMdd}", confirmation.TrackingNumber);
        Assert.Equal("TRY", confirmation.Currency);
        Assert.Equal(nameof(OrderStatus.Paid), confirmation.Status);
        Assert.Equal($"/api/public/tracking/{confirmation.TrackingNumber}", response.Headers.Location?.OriginalString);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.Orders.AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Cargo)
            .Include(o => o.Payments)
            .Include(o => o.Events)
            .SingleAsync(o => o.TrackingNumber == confirmation.TrackingNumber);
        var tariff = await db.Tariffs.AsNoTracking().SingleAsync(t => t.CompanyId == journey.CompanyId && t.IsActive);

        Assert.Equal(confirmation.OrderId, order.Id);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(journey.CompanyId, order.CompanyId);
        Assert.Equal((journey.TripId, journey.FromStopId, journey.ToStopId), (order.TripId, order.FromStopId, order.ToStopId));
        Assert.False(order.IsSimulated);
        Assert.Equal(("Deniz Aksoy", "5550000001", "deniz@example.com"), (order.Customer.FullName, order.Customer.Phone, order.Customer.Email));
        Assert.Equal(("Mert Kaplan", "5550000002"), (order.ReceiverFullName, order.ReceiverPhone));

        Assert.Equal((tariff.BaseFee, tariff.PricePerUnit, tariff.PricePerUnitKm),
            (order.TariffBaseFee, order.TariffPricePerUnit, order.TariffPricePerUnitKm));
        Assert.Equal(journey.DistanceKm, order.DistanceKm);
        var expectedPrice = PriceCalculator.Calculate(
            new TariffRates(tariff.BaseFee, tariff.PricePerUnit, tariff.PricePerUnitKm), 6m, 9.5m, journey.DistanceKm);
        Assert.Equal(expectedPrice, order.DeclaredPrice);
        Assert.Equal(expectedPrice, order.TotalPrice);
        Assert.Equal(expectedPrice, confirmation.TotalPrice);
        Assert.NotEqual(default, order.KvkkAcceptedAt);
        Assert.NotEqual(default, order.TermsAcceptedAt);

        Assert.Equal((6m, 9.5m, "Kitap kolisi"), (order.Cargo.DeclaredKg, order.Cargo.DeclaredDesi, order.Cargo.Description));
        Assert.Null(order.Cargo.ActualKg);

        var payment = Assert.Single(order.Payments);
        Assert.Equal((PaymentType.Charge, PaymentStatus.Succeeded, expectedPrice), (payment.Type, payment.Status, payment.Amount));
        Assert.Equal("1234", payment.CardLast4);

        var created = Assert.Single(order.Events);
        Assert.Equal(ShipmentEventType.OrderCreated, created.Type);
        Assert.Null(created.StationId);

        var after = await LoadsAsync(journey.TripId);
        Assert.Equal(before[0], after[0]);
        Assert.Equal((before[1].Kg + 6m, before[1].Desi + 9.5m), after[1]);
        Assert.Equal((before[2].Kg + 6m, before[2].Desi + 9.5m), after[2]);
        foreach (var sequence in after.Keys.Where(k => k > 2))
        {
            Assert.Equal(before[sequence], after[sequence]);
        }
    }

    [Fact]
    public async Task Parcel_bigger_than_the_free_capacity_is_409_and_writes_nothing()
    {
        var journey = await TomorrowJourneyAsync(1);
        await LeaveFreeKgOnLastSegmentAsync(journey.TripId, 15m);
        var loads = await LoadsAsync(journey.TripId);
        var rows = await RowCountsAsync();

        var response = await PostAsync(Body(journey.TripId, journey.FromStopId, journey.ToStopId, 16m, 1m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Bu seferde yer kalmadı", (await JsonAsync(response)).GetProperty("title").GetString());
        Assert.Equal(rows, await RowCountsAsync());
        Assert.Equal(loads, await LoadsAsync(journey.TripId));
    }

    [Fact]
    public async Task Drop_off_before_boarding_is_400()
    {
        var journey = await TomorrowJourneyAsync(0);

        var response = await PostAsync(Body(journey.TripId, journey.ToStopId, journey.FromStopId, 1m, 1m));

        await AssertValidationErrorAsync(response, "toStopId");
    }

    [Fact]
    public async Task Unknown_trip_is_400()
    {
        var journey = await TomorrowJourneyAsync(0);

        var response = await PostAsync(Body(int.MaxValue, journey.FromStopId, journey.ToStopId, 1m, 1m));

        await AssertValidationErrorAsync(response, "tripId");
    }

    [Fact]
    public async Task Departed_trip_is_409()
    {
        var journey = await TomorrowJourneyAsync(2);
        await ChangeTripAsync(journey.TripId, trip => trip.Status = TripStatus.Departed);
        var rows = await RowCountsAsync();

        var response = await PostAsync(Body(journey.TripId, journey.FromStopId, journey.ToStopId, 1m, 1m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Bu sefer artık satışta değil", (await JsonAsync(response)).GetProperty("title").GetString());
        Assert.Equal(rows, await RowCountsAsync());
    }

    [Fact]
    public async Task Trip_that_already_left_the_boarding_stop_is_409()
    {
        var journey = await TomorrowJourneyAsync(3);
        await ChangeTripAsync(journey.TripId, trip =>
            trip.Stops.Single(s => s.Id == journey.FromStopId).DepartureAt = DateTime.UtcNow.AddMinutes(-5));

        var response = await PostAsync(Body(journey.TripId, journey.FromStopId, journey.ToStopId, 1m, 1m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Bu sefer artık satışta değil", (await JsonAsync(response)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Missing_acceptance_is_400()
    {
        var journey = await TomorrowJourneyAsync(0);
        var rows = await RowCountsAsync();

        var response = await PostAsync(Body(journey.TripId, journey.FromStopId, journey.ToStopId, 1m, 1m, cargoTerms: false));

        await AssertValidationErrorAsync(response, "acceptances");
        Assert.Equal(rows, await RowCountsAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Missing_measurement_difference_acceptance_is_400(bool? measurementDifference)
    {
        var journey = await TomorrowJourneyAsync(0);
        var rows = await RowCountsAsync();

        var response = await PostAsync(Body(journey.TripId, journey.FromStopId, journey.ToStopId, 1m, 1m,
            measurementDifference: measurementDifference));

        await AssertValidationErrorAsync(response, "acceptances");
        Assert.Equal(rows, await RowCountsAsync());
    }

    [Theory]
    [InlineData("4111-1111-abcd-1234")]
    [InlineData("4111 1111 111")]
    [InlineData("4111.1111.1111.1234")]
    [InlineData("------------")]
    public async Task Bad_card_number_is_400(string cardNumber)
    {
        var journey = await TomorrowJourneyAsync(0);

        var response = await PostAsync(Body(journey.TripId, journey.FromStopId, journey.ToStopId, 1m, 1m, cardNumber));

        await AssertValidationErrorAsync(response, "payment.cardNumber");
    }

    [Fact]
    public async Task Simulated_booking_through_the_service_is_flagged()
    {
        var journey = await TomorrowJourneyAsync(0);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IOrderBookingService>();
        var result = await service.BookAsync(new BookingRequest(
            journey.TripId, journey.FromStopId, journey.ToStopId, 2m, 3m, null,
            "Simülasyon Gönderen", "5550000003", "sim@example.com", "Simülasyon Alıcı", "5550000004",
            CardLast4: null, IsSimulated: true));

        Assert.True(result.Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.Orders.AsNoTracking().Include(o => o.Payments)
            .SingleAsync(o => o.TrackingNumber == result.Confirmation!.TrackingNumber);
        Assert.True(order.IsSimulated);
        Assert.Null(Assert.Single(order.Payments).CardLast4);
    }
}
