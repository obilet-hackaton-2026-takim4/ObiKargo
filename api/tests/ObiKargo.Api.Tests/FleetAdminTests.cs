using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Features.Admin.Buses;
using ObiKargo.Api.Features.Admin.Tariffs;
using ObiKargo.Api.Features.Admin.Trips;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Orders;

namespace ObiKargo.Api.Tests;

// C5: trips, buses and tariffs management. Workstream C.

public class TripsAdminTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<(HttpClient Client, LoginResponse Login)> SignInAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return (client, login);
    }

    private async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int> CompanyIdAsync(int index) =>
        QueryAsync(db => db.Companies.OrderBy(c => c.Id).Skip(index).Select(c => c.Id).FirstAsync());

    private Task<List<int>> StationsAsync() =>
        QueryAsync(db => db.Stations.OrderBy(s => s.Id).Select(s => s.Id).Take(3).ToListAsync());

    /// <summary>A valid trip body on the calling company's first active bus, departing two days from now.</summary>
    private async Task<object> TripBodyAsync(int? companyId, int companyIndex, DateTime departureUtc)
    {
        var companyIdValue = await CompanyIdAsync(companyIndex);
        var busId = await QueryAsync(db => db.Buses
            .Where(b => b.CompanyId == companyIdValue && b.IsActive)
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .FirstAsync());
        var stations = await StationsAsync();

        return new
        {
            companyId,
            busId,
            stops = new object[]
            {
                new { stationId = stations[0], arrivalAt = (DateTime?)null, departureAt = (DateTime?)departureUtc, distanceFromStartKm = 0 },
                new { stationId = stations[1], arrivalAt = (DateTime?)departureUtc.AddHours(2), departureAt = (DateTime?)departureUtc.AddHours(2).AddMinutes(15), distanceFromStartKm = 110 },
                new { stationId = stations[2], arrivalAt = (DateTime?)departureUtc.AddHours(5), departureAt = (DateTime?)null, distanceFromStartKm = 450 },
            },
        };
    }

    [Fact]
    public async Task Company_users_see_only_their_own_trips_and_cannot_widen_scope()
    {
        var ownCompanyId = await CompanyIdAsync(1);
        var (client, _) = await SignInAsync(DbSeeder.SecondCompanyAdminEmail, ApiFactory.CompanyPassword);

        var page = await client.GetFromJsonAsync<Paged<TripListItem>>("/api/admin/trips?pageSize=100");
        Assert.NotEmpty(page!.Items);
        Assert.All(page.Items, i => Assert.Equal(ownCompanyId, i.CompanyId));

        var otherCompanyId = await CompanyIdAsync(0);
        var widened = await client.GetFromJsonAsync<Paged<TripListItem>>($"/api/admin/trips?companyId={otherCompanyId}&pageSize=100");
        Assert.All(widened!.Items, i => Assert.Equal(ownCompanyId, i.CompanyId));
    }

    [Fact]
    public async Task Site_admin_can_filter_trips_by_company()
    {
        var (client, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var firstCompanyId = await CompanyIdAsync(0);
        var secondCompanyId = await CompanyIdAsync(1);

        var all = await client.GetFromJsonAsync<Paged<TripListItem>>("/api/admin/trips?pageSize=100");
        Assert.Contains(all!.Items, i => i.CompanyId == firstCompanyId);
        Assert.Contains(all.Items, i => i.CompanyId == secondCompanyId);

        var onlySecond = await client.GetFromJsonAsync<Paged<TripListItem>>($"/api/admin/trips?companyId={secondCompanyId}&pageSize=100");
        Assert.NotEmpty(onlySecond!.Items);
        Assert.All(onlySecond.Items, i => Assert.Equal(secondCompanyId, i.CompanyId));
    }

    [Fact]
    public async Task Trip_list_filters_by_Istanbul_departure_day()
    {
        var companyId = await CompanyIdAsync(0);
        var trip = await QueryAsync(db => db.Trips
            .Where(t => t.CompanyId == companyId)
            .OrderBy(t => t.DepartureAt)
            .FirstAsync());
        var day = IstanbulTime.LocalDate(trip.DepartureAt);
        var otherDay = day.AddDays(7);
        var (client, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var sameDay = await client.GetFromJsonAsync<Paged<TripListItem>>(
            $"/api/admin/trips?companyId={companyId}&date={day:yyyy-MM-dd}&pageSize=100");
        Assert.Contains(sameDay!.Items, i => i.Id == trip.Id);

        var other = await client.GetFromJsonAsync<Paged<TripListItem>>(
            $"/api/admin/trips?companyId={companyId}&date={otherDay:yyyy-MM-dd}&pageSize=100");
        Assert.DoesNotContain(other!.Items, i => i.Id == trip.Id);
    }

    [Fact]
    public async Task Trip_detail_shows_stops_segments_and_free_capacity()
    {
        var companyId = await CompanyIdAsync(0);
        var tripId = await QueryAsync(db => db.Trips
            .Where(t => t.CompanyId == companyId)
            .OrderBy(t => t.DepartureAt)
            .Select(t => t.Id)
            .FirstAsync());
        var expected = await QueryAsync(db => db.Trips
            .AsNoTracking()
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(t => t.Segments)
            .SingleAsync(t => t.Id == tripId));
        var options = new CapacityOptions();
        var (client, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var detail = await client.GetFromJsonAsync<TripDetail>($"/api/admin/trips/{tripId}");

        Assert.NotNull(detail);
        Assert.Equal(tripId, detail!.Trip.Id);
        Assert.Equal(expected.Bus.PlateNumber, detail.Trip.BusPlate);
        Assert.Equal($"{expected.Bus.BusModel.Brand} {expected.Bus.BusModel.Model}", detail.Trip.BusModel);
        var cities = expected.Stops.OrderBy(s => s.Sequence).Select(s => s.Station.District.City.Name).ToList();
        Assert.Equal(string.Join(" - ", cities), detail.Trip.Route);
        Assert.Equal(expected.Stops.Count, detail.Trip.StopCount);

        Assert.Null(detail.Stops[0].ArrivalAt);
        Assert.Equal(expected.Stops[0].StationId, detail.Stops[0].StationId);
        Assert.Null(detail.Stops[^1].DepartureAt);
        Assert.Equal(expected.Stops.Count - 1, detail.Segments.Count);

        for (var i = 0; i < detail.Segments.Count; i++)
        {
            var segment = expected.Segments.Single(s => s.Sequence == i);
            var free = CapacityCalculator.FreeOnSegment(
                expected.Bus.BusModel.LuggageCapacityKg,
                expected.Bus.BusModel.LuggageCapacityDesi,
                new SegmentLoad(segment.SoldSeats, segment.CargoKg, segment.CargoDesi),
                options);
            Assert.Equal(segment.SoldSeats, detail.Segments[i].SoldSeats);
            Assert.Equal(segment.CargoKg, detail.Segments[i].CargoKg);
            Assert.Equal(free.Kg, detail.Segments[i].FreeKg);
            Assert.Equal(free.Desi, detail.Segments[i].FreeDesi);
        }
    }

    [Fact]
    public async Task Other_companys_trip_detail_is_404_for_company_user()
    {
        var otherCompanyId = await CompanyIdAsync(1);
        var tripId = await QueryAsync(db => db.Trips
            .Where(t => t.CompanyId == otherCompanyId)
            .OrderBy(t => t.DepartureAt)
            .Select(t => t.Id)
            .FirstAsync());
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);

        var response = await client.GetAsync($"/api/admin/trips/{tripId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Creating_a_trip_persists_stops_and_empty_segments()
    {
        var companyId = await CompanyIdAsync(0);
        var departure = DateTime.UtcNow.AddDays(2);
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var body = await TripBodyAsync(null, 0, departure);

        var response = await client.PostAsJsonAsync("/api/admin/trips", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var detail = await response.Content.ReadFromJsonAsync<TripDetail>();
        Assert.NotNull(detail);
        Assert.Equal(3, detail!.Stops.Count);
        Assert.Equal(2, detail.Segments.Count);
        Assert.All(detail.Segments, s => Assert.Equal(0, s.SoldSeats));

        var persisted = await QueryAsync(db => db.Trips
            .AsNoTracking()
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .SingleAsync(t => t.Id == detail.Trip.Id));
        Assert.Equal(companyId, persisted.CompanyId);
        Assert.Equal(TripStatus.Scheduled, persisted.Status);
        Assert.False(persisted.IsSimulated);
        Assert.True(Math.Abs((persisted.DepartureAt - departure).TotalSeconds) < 1, $"departure {persisted.DepartureAt} != {departure}");
        Assert.Equal(persisted.Stops[^1].ArrivalAt, persisted.ArrivalAt);
        var stations = await StationsAsync();
        Assert.Equal(stations, persisted.Stops.OrderBy(s => s.Sequence).Select(s => s.StationId).ToList());
        Assert.All(persisted.Segments, s => Assert.Equal((0m, 0m), (s.CargoKg, s.CargoDesi)));
    }

    [Fact]
    public async Task Creating_a_trip_with_anothers_bus_is_a_validation_problem()
    {
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var body = await TripBodyAsync(null, 1, DateTime.UtcNow.AddDays(2));

        var response = await client.PostAsJsonAsync("/api/admin/trips", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.True(problem!.Errors.ContainsKey("BusId"));
    }

    [Fact]
    public async Task Creating_a_trip_that_already_departed_is_a_validation_problem()
    {
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var body = await TripBodyAsync(null, 0, DateTime.UtcNow.AddHours(-1));

        var response = await client.PostAsJsonAsync("/api/admin/trips", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal("Seferin kalkış saati gelecekte olmalıdır.", Assert.Single(problem!.Errors["Stops"]));
    }

    [Fact]
    public async Task Site_admin_must_name_a_company_when_creating_a_trip()
    {
        var (client, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var body = await TripBodyAsync(null, 0, DateTime.UtcNow.AddDays(2));

        var response = await client.PostAsJsonAsync("/api/admin/trips", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problem!.Errors.ContainsKey("CompanyId"));
    }

    [Fact]
    public async Task Cancelling_a_scheduled_trip_without_orders_sets_it_to_Cancelled()
    {
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var departure = DateTime.UtcNow.AddDays(3);
        var created = await client.PostAsJsonAsync("/api/admin/trips", await TripBodyAsync(null, 0, departure));
        var detail = await created.Content.ReadFromJsonAsync<TripDetail>();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var response = await client.PostAsync($"/api/admin/trips/{detail!.Trip.Id}/cancel", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await response.Content.ReadFromJsonAsync<TripDetail>();
        Assert.Equal(nameof(TripStatus.Cancelled), cancelled!.Trip.Status);
        var persisted = await QueryAsync(db => db.Trips.AsNoTracking().SingleAsync(t => t.Id == detail.Trip.Id));
        Assert.Equal(TripStatus.Cancelled, persisted.Status);
    }

    [Fact]
    public async Task Cancelling_a_trip_with_active_orders_is_409()
    {
        var companyId = await CompanyIdAsync(0);
        var departure = DateTime.UtcNow.AddDays(4);
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var created = await client.PostAsJsonAsync("/api/admin/trips", await TripBodyAsync(null, 0, departure));
        var detail = (await created.Content.ReadFromJsonAsync<TripDetail>())!;

        await using var scope = factory.Services.CreateAsyncScope();
        var booking = scope.ServiceProvider.GetRequiredService<IOrderBookingService>();
        var stops = await QueryAsync(db => db.TripStops
            .AsNoTracking()
            .Where(s => s.TripId == detail.Trip.Id)
            .OrderBy(s => s.Sequence)
            .ToListAsync());
        var result = await booking.BookAsync(new BookingRequest(
            detail.Trip.Id, stops[0].Id, stops[^1].Id, 5m, 9m, "İptal testi",
            "Test Gönderen", "5550000001", "gonderen@example.com", "Test Alıcı", "5550000002", "4242"));
        Assert.True(result.Succeeded);

        var response = await client.PostAsync($"/api/admin/trips/{detail.Trip.Id}/cancel", content: null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.False(string.IsNullOrEmpty(problem!.Title));
    }
}

public class BusesAdminTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<(HttpClient Client, LoginResponse Login)> SignInAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return (client, login);
    }

    private async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int> CompanyIdAsync(int index) =>
        QueryAsync(db => db.Companies.OrderBy(c => c.Id).Skip(index).Select(c => c.Id).FirstAsync());

    [Fact]
    public async Task Bus_models_come_from_the_database()
    {
        var expected = await QueryAsync(db => db.BusModels.OrderBy(m => m.Id).ToListAsync());
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);

        var models = await client.GetFromJsonAsync<List<BusModelDto>>("/api/admin/bus-models");

        Assert.Equal(expected.Count, models!.Count);
        Assert.Equal(expected[0].Brand, models[0].Brand);
        Assert.Equal(expected[0].SeatCount, models[0].SeatCount);
    }

    [Fact]
    public async Task Buses_list_is_scoped_to_the_company()
    {
        var ownCompanyId = await CompanyIdAsync(1);
        var (client, _) = await SignInAsync(DbSeeder.SecondCompanyAdminEmail, ApiFactory.CompanyPassword);

        var buses = await client.GetFromJsonAsync<List<BusDto>>("/api/admin/buses");

        Assert.NotEmpty(buses!);
        Assert.All(buses!, b => Assert.Equal(ownCompanyId, b.CompanyId));
    }

    [Fact]
    public async Task Creating_a_bus_persists_it_and_duplicate_plates_are_409()
    {
        var companyId = await CompanyIdAsync(0);
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var modelId = await QueryAsync(db => db.BusModels.OrderBy(m => m.Id).Select(m => m.Id).FirstAsync());

        var created = await client.PostAsJsonAsync("/api/admin/buses", new { busModelId = modelId, plateNumber = "34 TST 001" });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await created.Content.ReadFromJsonAsync<BusDto>();
        Assert.NotNull(dto);
        Assert.True(dto!.IsActive);
        var persisted = await QueryAsync(db => db.Buses.AsNoTracking().SingleAsync(b => b.Id == dto.Id));
        Assert.Equal(companyId, persisted.CompanyId);
        Assert.Equal("34 TST 001", persisted.PlateNumber);

        var duplicate = await client.PostAsJsonAsync("/api/admin/buses", new { busModelId = modelId, plateNumber = "34 tst 001" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Bus_status_can_be_set_and_anothers_bus_is_404()
    {
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var modelId = await QueryAsync(db => db.BusModels.OrderBy(m => m.Id).Select(m => m.Id).FirstAsync());
        var created = await client.PostAsJsonAsync("/api/admin/buses", new { busModelId = modelId, plateNumber = "34 TST 002" });
        var dto = (await created.Content.ReadFromJsonAsync<BusDto>())!;

        var deactivated = await client.PostAsJsonAsync($"/api/admin/buses/{dto.Id}/status", new { isActive = false });

        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        var updated = await deactivated.Content.ReadFromJsonAsync<BusDto>();
        Assert.False(updated!.IsActive);
        var persisted = await QueryAsync(db => db.Buses.AsNoTracking().SingleAsync(b => b.Id == dto.Id));
        Assert.False(persisted.IsActive);

        var otherCompanyId = await CompanyIdAsync(1);
        var otherBusId = await QueryAsync(db => db.Buses
            .Where(b => b.CompanyId == otherCompanyId)
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .FirstAsync());
        var foreign = await client.PostAsJsonAsync($"/api/admin/buses/{otherBusId}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        var missing = await client.PostAsJsonAsync("/api/admin/buses/999999/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}

public class TariffsAdminTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<(HttpClient Client, LoginResponse Login)> SignInAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return (client, login);
    }

    private async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int> CompanyIdAsync(int index) =>
        QueryAsync(db => db.Companies.OrderBy(c => c.Id).Skip(index).Select(c => c.Id).FirstAsync());

    private static object TariffBody(string name, bool isActive = true) => new
    {
        name,
        baseFee = 75m,
        pricePerUnit = 5m,
        pricePerUnitKm = 0.015m,
        validFrom = DateTime.UtcNow.AddDays(1),
        isActive,
    };

    [Fact]
    public async Task Tariffs_list_is_scoped_to_the_company()
    {
        var ownCompanyId = await CompanyIdAsync(1);
        var (client, _) = await SignInAsync(DbSeeder.SecondCompanyAdminEmail, ApiFactory.CompanyPassword);

        var tariffs = await client.GetFromJsonAsync<List<TariffDto>>("/api/admin/tariffs");

        Assert.NotEmpty(tariffs!);
        Assert.All(tariffs!, t => Assert.Equal(ownCompanyId, t.CompanyId));
    }

    [Fact]
    public async Task Creating_an_active_tariff_deactivates_the_previous_one()
    {
        var companyId = await CompanyIdAsync(0);
        var previousActiveId = await QueryAsync(db => db.Tariffs
            .Where(t => t.CompanyId == companyId && t.IsActive)
            .Select(t => t.Id)
            .FirstAsync());
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);

        var created = await client.PostAsJsonAsync("/api/admin/tariffs", TariffBody("Yaz tarifesi"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await created.Content.ReadFromJsonAsync<TariffDto>();
        Assert.NotNull(dto);
        Assert.True(dto!.IsActive);

        var previous = await QueryAsync(db => db.Tariffs.AsNoTracking().SingleAsync(t => t.Id == previousActiveId));
        Assert.False(previous.IsActive);

        var activeCount = await QueryAsync(db => db.Tariffs.CountAsync(t => t.CompanyId == companyId && t.IsActive));
        Assert.Equal(1, activeCount);
    }

    [Fact]
    public async Task Updating_a_tariff_and_activating_it_deactivates_the_others()
    {
        var companyId = await CompanyIdAsync(0);
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var created = await client.PostAsJsonAsync("/api/admin/tariffs", TariffBody("Kış tarifesi"));
        var dto = (await created.Content.ReadFromJsonAsync<TariffDto>())!;

        // Deactivate it via update, then activate it again: the seed tariff must step aside both times.
        var deactivated = await client.PutAsJsonAsync($"/api/admin/tariffs/{dto.Id}", TariffBody("Kış tarifesi 2027", isActive: false));
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);

        var activated = await client.PutAsJsonAsync($"/api/admin/tariffs/{dto.Id}", TariffBody("Kış tarifesi 2027", isActive: true));
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        var updated = await activated.Content.ReadFromJsonAsync<TariffDto>();
        Assert.True(updated!.IsActive);
        Assert.Equal("Kış tarifesi 2027", updated.Name);

        var activeCount = await QueryAsync(db => db.Tariffs.CountAsync(t => t.CompanyId == companyId && t.IsActive));
        Assert.Equal(1, activeCount);
    }

    [Fact]
    public async Task Other_companys_tariff_is_404_for_company_user()
    {
        var otherCompanyId = await CompanyIdAsync(1);
        var tariffId = await QueryAsync(db => db.Tariffs
            .Where(t => t.CompanyId == otherCompanyId)
            .OrderBy(t => t.Id)
            .Select(t => t.Id)
            .FirstAsync());
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);

        var response = await client.PutAsJsonAsync($"/api/admin/tariffs/{tariffId}", TariffBody("Yetkisiz"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
