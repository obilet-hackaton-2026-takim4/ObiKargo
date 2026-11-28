using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;

namespace ObiKargo.Api.Tests;

public class SeedCatalogTests
{
    [Fact]
    public void Geography_file_has_every_city_and_district()
    {
        var geography = DbSeeder.LoadGeography();

        Assert.Equal(81, geography.Count);
        Assert.Equal(Enumerable.Range(1, 81), geography.Select(c => c.PlateCode).Order());
        Assert.Equal(973, geography.Sum(c => c.Districts.Count));
    }

    [Fact]
    public void Every_seed_station_points_at_a_real_district()
    {
        var districts = DbSeeder.LoadGeography()
            .SelectMany(c => c.Districts.Select(d => (c.Name, d)))
            .ToHashSet();

        var unknown = SeedCatalog.Stations.Where(s => !districts.Contains((s.City, s.District))).ToList();

        Assert.Empty(unknown);
    }

    [Fact]
    public void Every_route_uses_known_stations_and_moves_forward_in_distance_and_time()
    {
        var keys = SeedCatalog.Stations.Select(s => s.Key).ToHashSet();
        Assert.Equal(SeedCatalog.Stations.Count, keys.Count);

        foreach (var route in SeedCatalog.Routes)
        {
            Assert.True(route.Stops.Count >= 2, route.Key);
            Assert.All(route.Stops, stop => Assert.Contains(stop.StationKey, keys));
            Assert.Equal(0, route.Stops[0].Km);
            Assert.Equal(0, route.Stops[0].Minutes);
            for (var i = 1; i < route.Stops.Count; i++)
            {
                Assert.True(route.Stops[i].Km > route.Stops[i - 1].Km, $"{route.Key} km at stop {i}");
                Assert.True(route.Stops[i].Minutes > route.Stops[i - 1].Minutes, $"{route.Key} minutes at stop {i}");
            }
        }
    }

    [Fact]
    public void Every_station_is_served_by_at_least_one_route()
    {
        var used = SeedCatalog.Routes.SelectMany(r => r.Stops).Select(s => s.StationKey).ToHashSet();

        Assert.Empty(SeedCatalog.Stations.Where(s => !used.Contains(s.Key)).Select(s => s.Key));
    }

    [Fact]
    public void Dummy_fleet_matches_the_agreed_size()
    {
        Assert.Equal(10, SeedCatalog.Companies.Count);
        Assert.Equal(5, SeedCatalog.BusModels.Count);
        Assert.Equal(3, SeedCatalog.BusModels.Select(m => m.Brand).Distinct().Count());
    }
}

public class DbSeederTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Seed_fills_reference_data_fleet_and_users()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(81, await db.Cities.CountAsync());
        Assert.Equal(973, await db.Districts.CountAsync());
        Assert.Equal(SeedCatalog.Stations.Count, await db.Stations.CountAsync());
        Assert.Equal(10, await db.Companies.CountAsync());
        Assert.Equal(40, await db.Buses.CountAsync());
        Assert.Equal(10, await db.Tariffs.CountAsync(t => t.IsActive));
        Assert.Equal(Permissions.All.Count, await db.Permissions.CountAsync());
        Assert.Equal(3, await db.Roles.CountAsync());
        Assert.Equal(4, await db.AdminUsers.CountAsync());
        Assert.Equal(1, await db.AdminUsers.CountAsync(u => u.CompanyId == null));
    }

    [Fact]
    public async Task Seed_creates_a_consistent_timetable_for_the_whole_horizon()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var capacity = new CapacityOptions();

        var trips = await db.Trips
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .AsSplitQuery()
            .ToListAsync();

        // 10 companies x 2 routes x 2 directions, every day.
        Assert.Equal(40 * SeedCatalog.TripHorizonDays, trips.Count);

        foreach (var trip in trips)
        {
            var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
            var segments = trip.Segments.OrderBy(s => s.Sequence).ToList();

            Assert.Equal(trip.CompanyId, trip.Bus.CompanyId);
            Assert.Equal(stops.Count - 1, segments.Count);
            Assert.Null(stops[0].ArrivalAt);
            Assert.Null(stops[^1].DepartureAt);
            Assert.Equal(trip.DepartureAt, stops[0].DepartureAt);
            Assert.Equal(trip.ArrivalAt, stops[^1].ArrivalAt);

            for (var i = 1; i < stops.Count; i++)
            {
                var previousDeparture = stops[i - 1].DepartureAt!.Value;
                Assert.True(stops[i].ArrivalAt > previousDeparture, $"trip {trip.Id}: stop {i} arrives before the previous stop departs");
                Assert.True(stops[i].DistanceFromStartKm > stops[i - 1].DistanceFromStartKm);
                if (stops[i].DepartureAt is { } departure)
                {
                    Assert.True(departure > stops[i].ArrivalAt);
                }
            }

            for (var i = 0; i < segments.Count; i++)
            {
                Assert.Equal(stops[i].Id, segments[i].FromStopId);
                Assert.Equal(stops[i + 1].Id, segments[i].ToStopId);
                Assert.InRange(segments[i].SoldSeats, 0, trip.Bus.BusModel.SeatCount);

                // Seeded cargo must fit: free capacity before the cargo is at least the cargo itself.
                var freeWithoutCargo = CapacityCalculator.FreeOnSegment(
                    trip.Bus.BusModel.LuggageCapacityKg,
                    trip.Bus.BusModel.LuggageCapacityDesi,
                    new SegmentLoad(segments[i].SoldSeats, 0m, 0m),
                    capacity);
                Assert.True(freeWithoutCargo.CanFit(segments[i].CargoKg, segments[i].CargoDesi));
            }
        }
    }

    [Fact]
    public async Task Seeding_again_adds_nothing()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = (await db.Trips.CountAsync(), await db.Stations.CountAsync(), await db.AdminUsers.CountAsync(), await db.Cities.CountAsync());

        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();

        var after = (await db.Trips.CountAsync(), await db.Stations.CountAsync(), await db.AdminUsers.CountAsync(), await db.Cities.CountAsync());
        Assert.Equal(before, after);
    }
}
