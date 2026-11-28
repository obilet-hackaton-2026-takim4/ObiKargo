using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Companies;
using ObiKargo.Api.Features.Admin.Trips;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Lookups;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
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

    [Fact]
    public async Task Cities_endpoint_lists_only_cities_with_a_station_unless_all_is_requested()
    {
        var client = factory.CreateClient();

        var served = await client.GetFromJsonAsync<List<CityDto>>("/api/public/cities");
        var all = await client.GetFromJsonAsync<List<CityDto>>("/api/public/cities?all=true");

        var expected = SeedCatalog.Stations.Select(s => s.City).Distinct().Count();
        Assert.Equal(expected, served!.Count);
        Assert.Equal(81, all!.Count);
        Assert.Contains(served, c => c.Name == "İstanbul");
    }

    [Fact]
    public async Task Stations_can_be_filtered_by_city()
    {
        var client = factory.CreateClient();
        var cities = await client.GetFromJsonAsync<List<CityDto>>("/api/public/cities");
        var ankara = cities!.Single(c => c.Name == "Ankara");

        var stations = await client.GetFromJsonAsync<List<StationDto>>($"/api/public/stations?cityId={ankara.Id}");

        Assert.Equal(2, stations!.Count);
        Assert.All(stations, s => Assert.Equal("Ankara", s.CityName));
    }

    [Fact]
    public async Task Search_rejects_a_parcel_with_neither_kg_nor_desi()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/public/trips/search?fromCityId=1&toCityId=2&date=2026-12-01&kg=0&desi=0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Search_returns_the_contract_shape()
    {
        var client = factory.CreateClient();
        var cities = await client.GetFromJsonAsync<List<CityDto>>("/api/public/cities");
        var istanbul = cities!.Single(c => c.Name == "İstanbul").Id;
        var ankara = cities!.Single(c => c.Name == "Ankara").Id;
        var tomorrow = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1);

        var results = await client.GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/public/trips/search?fromCityId={istanbul}&toCityId={ankara}&date={tomorrow:yyyy-MM-dd}&kg=12&desi=18");

        Assert.NotEmpty(results!);
        Assert.All(results!, r => Assert.True(r.Stops.Count >= 2));
    }

    [Fact]
    public async Task Order_without_legal_acceptances_is_rejected()
    {
        var client = factory.CreateClient();
        var body = new
        {
            tripId = 1,
            fromStopId = 1,
            toStopId = 2,
            cargo = new { kg = 5, desi = 9 },
            sender = new { fullName = "Deniz Aksoy", phone = "5550000001", email = "deniz@example.com" },
            receiver = new { fullName = "Mert Kaplan", phone = "5550000002" },
            payment = new { cardHolder = "Deniz Aksoy", cardNumber = "4242424242424242", expiry = "12/29", cvv = "123" },
            acceptances = new { kvkk = true, distanceSales = true, cargoTerms = false, measurementDifference = true },
        };

        var response = await client.PostAsJsonAsync("/api/public/orders", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_tracking_number_is_404()
    {
        var response = await factory.CreateClient().GetAsync("/api/public/tracking/OBK0000000000");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Login_fails_with_a_wrong_password_and_does_not_say_why()
    {
        var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/admin/auth/login",
            new LoginRequest { Email = DbSeeder.SiteAdminEmail, Password = "nope-nope" });
        var unknownUser = await client.PostAsJsonAsync("/api/admin/auth/login",
            new LoginRequest { Email = "kimse@obikargo.test", Password = "nope-nope" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);

        // Apart from the per-request traceId the two answers must be indistinguishable.
        var first = (await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>())!;
        var second = (await unknownUser.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal((first.Title, first.Detail, first.Status, first.Type), (second.Title, second.Detail, second.Status, second.Type));
    }

    [Fact]
    public async Task Site_admin_gets_every_permission_and_no_company()
    {
        var (client, login) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var me = await client.GetFromJsonAsync<MeResponse>("/api/admin/auth/me");

        Assert.True(login.User.IsSiteAdmin);
        Assert.Null(me!.CompanyId);
        Assert.Equal(Permissions.All.Keys.Order(), me.Permissions);
        Assert.Equal([RoleNames.SiteAdmin], me.Roles);
    }

    [Fact]
    public async Task Company_admin_is_scoped_to_a_company_and_lacks_site_permissions()
    {
        var (client, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);

        var me = await client.GetFromJsonAsync<MeResponse>("/api/admin/auth/me");

        Assert.False(me!.IsSiteAdmin);
        Assert.NotNull(me.CompanyId);
        Assert.NotNull(me.CompanyName);
        Assert.DoesNotContain(Permissions.CompaniesManage, me.Permissions);
        Assert.Contains(Permissions.TripsManage, me.Permissions);
    }

    [Fact]
    public async Task Admin_endpoints_need_a_token()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/trips")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/companies")).StatusCode);
    }

    [Fact]
    public async Task Company_users_cannot_reach_site_admin_screens()
    {
        var (admin, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var (staff, _) = await SignInAsync(DbSeeder.CompanyStaffEmail, ApiFactory.CompanyPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/companies")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/tariffs")).StatusCode);

        // Staff can see trips and measure cargo, nothing else.
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/admin/trips")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/admin/shipments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/admin/tariffs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/admin/reports/daily")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task Site_admin_reaches_site_admin_screens()
    {
        var (client, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var companies = await client.GetFromJsonAsync<List<CompanyDto>>("/api/admin/companies");
        var trips = await client.GetFromJsonAsync<Paged<TripListItem>>("/api/admin/trips");

        Assert.NotEmpty(companies!);
        Assert.NotEmpty(trips!.Items);
    }

    [Fact]
    public async Task OpenApi_document_is_served_and_marks_protected_endpoints()
    {
        var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json");

        Assert.Contains("\"/api/public/trips/search\"", json);
        Assert.Contains("\"/api/admin/shipments/{orderId}/measure\"", json);
        Assert.Contains("\"Bearer\"", json);
    }
}
