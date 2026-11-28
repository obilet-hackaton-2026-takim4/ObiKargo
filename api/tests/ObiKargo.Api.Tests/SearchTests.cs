using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Domain.Pricing;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>
/// Trip search (A1) over the seeded timetable. Own fixture because some tests change trips; those tests each use a day
/// of their own so they cannot affect the read-only tests, which search tomorrow (seeded trips start "today" in Turkey).
/// </summary>
public class SearchTests(SearchTests.Fixture fixture) : IClassFixture<SearchTests.Fixture>
{
    public sealed class Fixture : IAsyncLifetime
    {
        public ApiFactory Factory { get; } = new();
        public Task InitializeAsync() => Factory.InitializeAsync();
        public Task DisposeAsync() => Factory.DisposeAsync();
    }

    private sealed class FixedClock(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
    }

    private static readonly DateOnly Tomorrow = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1);

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = await action(db);
        await db.SaveChangesAsync();
        return result;
    }

    private void InvalidateSearchCache(params int[] tripIds)
    {
        var cache = fixture.Factory.Services.GetRequiredService<ISearchCache>();
        foreach (var tripId in tripIds)
        {
            cache.InvalidateTrip(tripId);
        }
    }

    private Task<int> CityIdAsync(string name) =>
        WithDbAsync(db => db.Cities.Where(c => c.Name == name).Select(c => c.Id).SingleAsync());

    private static string Url(int from, int to, DateOnly date, decimal kg, decimal desi) =>
        FormattableString.Invariant($"/api/public/trips/search?fromCityId={from}&toCityId={to}&date={date:yyyy-MM-dd}&kg={kg}&desi={desi}");

    private async Task<List<TripSearchResult>> SearchAsync(
        string from, string to, DateOnly date, decimal kg = 10m, decimal desi = 12m, HttpClient? client = null)
    {
        client ??= fixture.Factory.CreateClient();
        var response = await client.GetAsync(Url(await CityIdAsync(from), await CityIdAsync(to), date, kg, desi));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<TripSearchResult>>())!;
    }

    [Fact]
    public void Seeded_istanbul_ankara_route_has_bolu_as_an_intermediate_stop()
    {
        // The tests below rely on this shape of the seed catalogue.
        var route = SeedCatalog.Routes.Single(r => r.Key == "ist-ank");
        Assert.Equal("ist-esenler", route.Stops[0].StationKey);
        Assert.Equal("ank-asti", route.Stops[^1].StationKey);
        Assert.Contains(route.Stops.Skip(1).SkipLast(1), s => s.StationKey == "bol");
    }

    [Fact]
    public async Task Search_only_returns_trips_going_in_the_requested_direction()
    {
        var forward = await SearchAsync("İstanbul", "Ankara", Tomorrow);
        var backward = await SearchAsync("Ankara", "İstanbul", Tomorrow);

        Assert.NotEmpty(forward);
        Assert.NotEmpty(backward);
        Assert.Empty(forward.Select(r => r.TripId).Intersect(backward.Select(r => r.TripId)));

        Assert.All(forward, r =>
        {
            Assert.Equal("İstanbul", r.FromStop.CityName);
            Assert.Equal("Ankara", r.ToStop.CityName);
            Assert.True(r.FromStop.Sequence < r.ToStop.Sequence);
        });
        Assert.All(backward, r =>
        {
            Assert.Equal("Ankara", r.FromStop.CityName);
            Assert.Equal("İstanbul", r.ToStop.CityName);
            Assert.True(r.FromStop.Sequence < r.ToStop.Sequence);
        });

        // Every trip that visits both cities on that day is in exactly one of the two lists.
        var istanbul = await CityIdAsync("İstanbul");
        var ankara = await CityIdAsync("Ankara");
        var (start, end) = IstanbulTime.DayRangeUtc(Tomorrow);
        var both = await WithDbAsync(db => db.Trips
            .Where(t => t.DepartureAt >= start && t.DepartureAt < end)
            .Where(t => t.Stops.Any(s => s.Station.District.CityId == istanbul) && t.Stops.Any(s => s.Station.District.CityId == ankara))
            .Select(t => t.Id)
            .ToListAsync());
        Assert.Equal(both.Order(), forward.Concat(backward).Select(r => r.TripId).Order());
    }

    [Fact]
    public async Task Results_carry_the_journey_between_the_boarding_and_drop_off_stops()
    {
        var results = await SearchAsync("İstanbul", "Ankara", Tomorrow, kg: 12m, desi: 18m);

        var (start, end) = IstanbulTime.DayRangeUtc(Tomorrow);
        Assert.All(results, r =>
        {
            Assert.Equal(r.FromStop, r.Stops[0]);
            Assert.Equal(r.ToStop, r.Stops[^1]);
            Assert.Equal(Enumerable.Range(r.FromStop.Sequence, r.ToStop.Sequence - r.FromStop.Sequence + 1), r.Stops.Select(s => s.Sequence));
            Assert.InRange(r.FromStop.DepartureAt!.Value, start, end.AddTicks(-1));
            Assert.Equal((int)Math.Round((r.ToStop.ArrivalAt!.Value - r.FromStop.DepartureAt!.Value).TotalMinutes), r.DurationMinutes);
            Assert.True(r.AvailableKg >= 12m && r.AvailableDesi >= 18m);
            Assert.Equal("TRY", r.Currency);
        });
    }

    [Fact]
    public async Task Intermediate_stop_on_the_same_trip_is_priced_by_its_own_distance()
    {
        var full = await SearchAsync("İstanbul", "Ankara", Tomorrow);
        var partial = await SearchAsync("İstanbul", "Bolu", Tomorrow);

        var toAnkara = full.First();
        var toBolu = Assert.Single(partial, r => r.TripId == toAnkara.TripId);

        Assert.Equal("Bolu", toBolu.ToStop.CityName);
        Assert.True(toBolu.ToStop.Sequence < toAnkara.ToStop.Sequence);
        Assert.True(toBolu.Price < toAnkara.Price);
        Assert.True(toBolu.DurationMinutes < toAnkara.DurationMinutes);
        // The shorter journey crosses a subset of the segments, so it can never have less room.
        Assert.True(toBolu.AvailableKg >= toAnkara.AvailableKg);
        Assert.True(toBolu.AvailableDesi >= toAnkara.AvailableDesi);

        var (tariff, fromKm, boluKm) = await WithDbAsync(async db =>
        {
            var trip = await db.Trips.Include(t => t.Stops).SingleAsync(t => t.Id == toAnkara.TripId);
            var rates = await db.Tariffs.Where(t => t.CompanyId == trip.CompanyId && t.IsActive).SingleAsync();
            return (rates,
                trip.Stops.Single(s => s.Id == toBolu.FromStop.StopId).DistanceFromStartKm,
                trip.Stops.Single(s => s.Id == toBolu.ToStop.StopId).DistanceFromStartKm);
        });
        var expected = PriceCalculator.Calculate(
            new TariffRates(tariff.BaseFee, tariff.PricePerUnit, tariff.PricePerUnitKm), 10m, 12m, boluKm - fromKm);
        Assert.Equal(expected, toBolu.Price);
    }

    [Fact]
    public async Task Trip_without_room_on_one_segment_is_not_listed_for_journeys_crossing_it()
    {
        var day = Tomorrow.AddDays(1);
        var trip = (await SearchAsync("İstanbul", "Ankara", day)).First();
        var bolu = (await SearchAsync("İstanbul", "Bolu", day)).Single(r => r.TripId == trip.TripId);

        // Leave exactly 5 kg free on the segment that starts at Bolu (only the full route crosses it).
        await WithDbAsync(async db =>
        {
            var options = fixture.Factory.Services.GetRequiredService<IOptions<CapacityOptions>>().Value;
            var entity = await db.Trips.Include(t => t.Bus).ThenInclude(b => b.BusModel).Include(t => t.Segments)
                .SingleAsync(t => t.Id == trip.TripId);
            var segment = entity.Segments.Single(s => s.Sequence == bolu.ToStop.Sequence);
            segment.CargoKg = entity.Bus.BusModel.LuggageCapacityKg - segment.SoldSeats * options.PassengerLuggageKg - 5m;
            return 0;
        });
        // Written behind the services' back, so drop the cached search the way the booking flow does.
        InvalidateSearchCache(trip.TripId);

        var tooBig = await SearchAsync("İstanbul", "Ankara", day, kg: 6m, desi: 1m);
        Assert.DoesNotContain(tooBig, r => r.TripId == trip.TripId);

        var fits = (await SearchAsync("İstanbul", "Ankara", day, kg: 5m, desi: 1m)).Single(r => r.TripId == trip.TripId);
        Assert.Equal(5m, fits.AvailableKg);

        var shorter = (await SearchAsync("İstanbul", "Bolu", day, kg: 6m, desi: 1m)).Single(r => r.TripId == trip.TripId);
        Assert.True(shorter.AvailableKg > fits.AvailableKg);
    }

    [Fact]
    public async Task Results_are_sorted_by_departure_from_the_boarding_stop()
    {
        // Several seeded routes leave İstanbul and stop in Kocaeli.
        var results = await SearchAsync("İstanbul", "Kocaeli", Tomorrow);

        Assert.True(results.Count >= 2);
        var departures = results.Select(r => r.FromStop.DepartureAt!.Value).ToList();
        Assert.Equal(departures.Order(), departures);
    }

    [Fact]
    public async Task Trips_that_are_not_scheduled_are_excluded()
    {
        var day = Tomorrow.AddDays(2);
        var before = await SearchAsync("İstanbul", "Kocaeli", day);
        Assert.True(before.Count >= 2);
        var cancelled = before[0].TripId;
        var departed = before[1].TripId;

        await WithDbAsync(async db =>
        {
            (await db.Trips.SingleAsync(t => t.Id == cancelled)).Status = TripStatus.Cancelled;
            (await db.Trips.SingleAsync(t => t.Id == departed)).Status = TripStatus.Departed;
            return 0;
        });
        InvalidateSearchCache(cancelled, departed);

        var after = await SearchAsync("İstanbul", "Kocaeli", day);
        Assert.DoesNotContain(after, r => r.TripId == cancelled || r.TripId == departed);
        Assert.Equal(before.Count - 2, after.Count);
    }

    [Fact]
    public async Task Trips_whose_boarding_stop_has_already_departed_are_excluded()
    {
        var all = await SearchAsync("İstanbul", "Kocaeli", Tomorrow);
        Assert.True(all.Count >= 2);
        var first = all[0];

        // Pretend it is one minute after the first trip left İstanbul.
        var now = first.FromStop.DepartureAt!.Value.AddMinutes(1);
        using var lateFactory = fixture.Factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedClock(now))));

        var later = await SearchAsync("İstanbul", "Kocaeli", Tomorrow, client: lateFactory.CreateClient());

        Assert.DoesNotContain(later, r => r.TripId == first.TripId);
        Assert.Equal(all.Where(r => r.FromStop.DepartureAt > now).Select(r => r.TripId), later.Select(r => r.TripId));
    }

    [Fact]
    public async Task Same_city_search_is_a_validation_error()
    {
        var istanbul = await CityIdAsync("İstanbul");

        var response = await fixture.Factory.CreateClient().GetAsync(Url(istanbul, istanbul, Tomorrow, 5m, 5m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Kalkış ve varış ili aynı olamaz.", problem!.Errors.SelectMany(e => e.Value));
    }
}
