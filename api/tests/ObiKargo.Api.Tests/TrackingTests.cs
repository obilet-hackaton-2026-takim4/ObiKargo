using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Tracking;

namespace ObiKargo.Api.Tests;

/// <summary>Own fixture: these tests write orders and must not affect the search tests.</summary>
public class TrackingTests(TrackingTests.Fixture fixture) : IClassFixture<TrackingTests.Fixture>
{
    public sealed class Fixture : IAsyncLifetime
    {
        public ApiFactory Factory { get; } = new();
        public Task InitializeAsync() => Factory.InitializeAsync();
        public Task DisposeAsync() => Factory.DisposeAsync();
    }

    /// <summary>What the test order looks like, read back from the seeded data it was built on.</summary>
    private sealed record Seeded(
        string TrackingNumber,
        string CompanyName,
        TripStop From,
        TripStop Via,
        TripStop To,
        Station FromStation,
        Station ViaStation,
        Station ToStation);

    /// <summary>
    /// Puts an in-transit order for stops 0 -> 2 on a seeded trip, the way A2 and the simulation will, with its
    /// events inserted out of chronological order.
    /// </summary>
    private async Task<Seeded> CreateOrderAsync()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var trip = await db.Trips
            .Include(t => t.Company)
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Where(t => t.Stops.Count >= 3)
            .OrderBy(t => t.Id)
            .Skip(Random.Shared.Next(0, 20))
            .FirstAsync();
        var from = trip.Stops.Single(s => s.Sequence == 0);
        var via = trip.Stops.Single(s => s.Sequence == 1);
        var to = trip.Stops.Single(s => s.Sequence == 2);

        var createdAt = from.DepartureAt!.Value.AddHours(-5);
        var departedAt = from.DepartureAt!.Value;
        var arrivedViaAt = via.ArrivalAt!.Value;

        var order = new Order
        {
            TrackingNumber = $"OBK{Random.Shared.NextInt64(1_000_000_000, 9_999_999_999)}",
            Customer = new Customer { FullName = "Test Gönderen", Phone = "+90 555 000 00 00", Email = "test@example.com" },
            CompanyId = trip.CompanyId,
            TripId = trip.Id,
            FromStopId = from.Id,
            ToStopId = to.Id,
            Status = OrderStatus.InTransit,
            ReceiverFullName = "Test Alıcı",
            ReceiverPhone = "+90 555 000 00 01",
            Cargo = new Cargo { DeclaredKg = 12m, DeclaredDesi = 20m, ActualKg = 13m, ActualDesi = 20m, PriceDifference = 15.5m },
            Events =
            [
                // Inserted newest first on purpose; the two DepartedStop rows share a timestamp to check the Id tiebreak.
                new ShipmentEvent { Type = ShipmentEventType.ArrivedAtStop, StationId = via.StationId, OccurredAt = arrivedViaAt },
                new ShipmentEvent { Type = ShipmentEventType.DepartedStop, StationId = from.StationId, OccurredAt = departedAt, Note = "ilk" },
                new ShipmentEvent { Type = ShipmentEventType.DepartedStop, StationId = from.StationId, OccurredAt = departedAt, Note = "ikinci" },
                new ShipmentEvent { Type = ShipmentEventType.OrderCreated, StationId = null, OccurredAt = createdAt },
                new ShipmentEvent { Type = ShipmentEventType.AcceptedAtStation, StationId = from.StationId, OccurredAt = createdAt.AddHours(2), Note = "Kargo tartıldı." },
            ],
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new Seeded(order.TrackingNumber, trip.Company.Name, from, via, to, from.Station, via.Station, to.Station);
    }

    private async Task<TrackingResult> GetOkAsync(string trackingNumber)
    {
        var response = await fixture.Factory.CreateClient()
            .GetAsync($"/api/public/tracking/{Uri.EscapeDataString(trackingNumber)}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TrackingResult>())!;
    }

    [Fact]
    public async Task Lookup_ignores_case_and_surrounding_spaces()
    {
        var seeded = await CreateOrderAsync();

        var result = await GetOkAsync($"  {seeded.TrackingNumber.ToLowerInvariant()} ");

        Assert.Equal(seeded.TrackingNumber, result.TrackingNumber);
    }

    [Fact]
    public async Task Result_has_the_order_stops_status_and_cargo()
    {
        var seeded = await CreateOrderAsync();

        var result = await GetOkAsync(seeded.TrackingNumber);

        Assert.Equal("InTransit", result.Status);
        Assert.Equal("Yolda", result.StatusText);
        Assert.Equal(seeded.CompanyName, result.CompanyName);

        Assert.Equal(seeded.From.Id, result.From.StopId);
        Assert.Equal(seeded.FromStation.Name, result.From.StationName);
        Assert.Equal(seeded.FromStation.District.City.Name, result.From.CityName);
        Assert.Equal(seeded.FromStation.District.Name, result.From.DistrictName);
        Assert.Equal(seeded.To.Id, result.To.StopId);
        Assert.Equal(2, result.To.Sequence);
        Assert.Equal(seeded.ToStation.Name, result.To.StationName);
        Assert.Equal(seeded.ToStation.District.City.Name, result.To.CityName);
        Assert.Equal(seeded.To.ArrivalAt, result.EstimatedArrivalAt);
        Assert.Equal(DateTimeKind.Utc, result.EstimatedArrivalAt.Kind);

        Assert.Equal(new TrackedCargo(12m, 20m, 13m, 20m, 15.5m), result.Cargo);
    }

    [Fact]
    public async Task Events_are_oldest_first_with_places_from_the_event_station()
    {
        var seeded = await CreateOrderAsync();

        var events = (await GetOkAsync(seeded.TrackingNumber)).Events;

        Assert.Equal(
            ["OrderCreated", "AcceptedAtStation", "DepartedStop", "DepartedStop", "ArrivedAtStop"],
            events.Select(e => e.Type));
        Assert.Equal(events.Select(e => e.OccurredAt).Order(), events.Select(e => e.OccurredAt));
        Assert.Equal(["ilk", "ikinci"], events.Where(e => e.Type == "DepartedStop").Select(e => e.Description));

        var created = events[0];
        Assert.Equal("Sipariş oluşturuldu", created.Title);
        Assert.Null(created.StationName);
        Assert.Null(created.CityName);
        Assert.Null(created.DistrictName);

        var accepted = events[1];
        Assert.Equal("Kargo teslim alındı", accepted.Title);
        Assert.Equal("Kargo tartıldı.", accepted.Description);
        Assert.Equal(seeded.FromStation.Name, accepted.StationName);
        Assert.Equal(seeded.FromStation.District.Name, accepted.DistrictName);
        Assert.Equal(seeded.FromStation.District.City.Name, accepted.CityName);

        var arrived = events[4];
        Assert.Equal("Ara durağa ulaştı", arrived.Title);
        Assert.Equal(seeded.ViaStation.Name, arrived.StationName);
        Assert.Equal(seeded.ViaStation.District.Name, arrived.DistrictName);
        Assert.Equal(seeded.ViaStation.District.City.Name, arrived.CityName);
        Assert.Equal(seeded.Via.ArrivalAt, arrived.OccurredAt);
    }

    [Fact]
    public async Task Unknown_number_is_a_turkish_404_problem()
    {
        var response = await fixture.Factory.CreateClient().GetAsync("/api/public/tracking/OBK0000000001");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal("Gönderi bulunamadı", problem.Title);
        Assert.Equal("'OBK0000000001' takip numarasına ait bir gönderi bulunamadı.", problem.Detail);
    }

    [Fact]
    public async Task Service_is_usable_directly_for_the_support_chat()
    {
        var seeded = await CreateOrderAsync();

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var tracking = scope.ServiceProvider.GetRequiredService<ITrackingService>();

        var found = await tracking.FindAsync($" {seeded.TrackingNumber.ToLowerInvariant()}");
        Assert.NotNull(found);
        Assert.Equal(seeded.TrackingNumber, found.TrackingNumber);
        Assert.Equal(5, found.Events.Count);

        Assert.Null(await tracking.FindAsync("OBK0000000001"));
        Assert.Null(await tracking.FindAsync("   "));
    }

    [Fact]
    public void Arrival_title_tells_the_drop_off_station_from_an_intermediate_one()
    {
        Assert.Equal("Varış durağına ulaştı", TrackingTexts.EventTitle(ShipmentEventType.ArrivedAtStop, isDropOffStation: true));
        Assert.Equal("Ara durağa ulaştı", TrackingTexts.EventTitle(ShipmentEventType.ArrivedAtStop, isDropOffStation: false));
        Assert.Equal("Durağa ulaştı", TrackingTexts.EventTitle(ShipmentEventType.ArrivedAtStop));
    }
}
