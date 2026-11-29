using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

public class ShipmentStatusTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record SeededOrder(int Id, int CompanyId, string FromCity, string FromStationName, string ToCity, string ToStationName);

    private async Task<(HttpClient Client, LoginResponse Login)> SignInAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return (client, login);
    }

    private async Task<int> CompanyIdAsync(int index)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Companies.OrderBy(c => c.Id).Skip(index).Select(c => c.Id).FirstAsync();
    }

    private async Task<SeededOrder> CreateOrderAsync(int companyId, string trackingNumber, OrderStatus status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trip = await db.Trips
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Where(t => t.CompanyId == companyId)
            .OrderBy(t => t.DepartureAt)
            .FirstAsync();
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        var fromStop = stops[0];
        var toStop = stops[^1];
        var now = DateTime.UtcNow;

        var order = new Order
        {
            TrackingNumber = trackingNumber,
            CompanyId = companyId,
            TripId = trip.Id,
            FromStopId = fromStop.Id,
            ToStopId = toStop.Id,
            Status = status,
            ReceiverFullName = "Test Alıcı",
            ReceiverPhone = "5550000002",
            DeclaredPrice = 148.00m,
            TotalPrice = 148.00m,
            TariffBaseFee = 60m,
            TariffPricePerUnit = 4.5m,
            TariffPricePerUnitKm = 0.012m,
            DistanceKm = toStop.DistanceFromStartKm - fromStop.DistanceFromStartKm,
            KvkkAcceptedAt = now,
            TermsAcceptedAt = now,
            CreatedAt = now,
            Customer = new Customer
            {
                FullName = "Test Gönderen",
                Phone = "5550000001",
                Email = "gonderen@example.com",
                CreatedAt = now,
            },
            Cargo = new Cargo { Description = "Test kolisi", DeclaredKg = 5m, DeclaredDesi = 9m },
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new SeededOrder(
            order.Id,
            companyId,
            fromStop.Station.District.City.Name,
            fromStop.Station.Name,
            toStop.Station.District.City.Name,
            toStop.Station.Name);
    }

    private static UpdateShipmentStatusRequest Move(string status) => new() { Status = status };

    [Fact]
    public async Task ReadyForPickup_can_be_delivered_and_writes_a_destination_event()
    {
        var companyId = await CompanyIdAsync(0);
        var order = await CreateOrderAsync(companyId, "OBK9000000101", OrderStatus.ReadyForPickup);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move("Delivered"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await response.Content.ReadFromJsonAsync<ShipmentDetail>();
        Assert.Equal("Delivered", detail!.Shipment.Status);
        Assert.Equal("Teslim edildi", detail.Shipment.StatusText);

        var delivered = Assert.Single(detail.Events, e => e.Type == nameof(ShipmentEventType.Delivered));
        Assert.Equal("Teslim edildi", delivered.Title);
        Assert.Equal(order.ToCity, delivered.CityName);
        Assert.Equal(order.ToStationName, delivered.StationName);
        Assert.True(delivered.OccurredAt > DateTime.UtcNow.AddMinutes(-5));

        // The change is persisted and a second manual move is rejected without writing anything.
        var fresh = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{order.Id}");
        Assert.Equal("Delivered", fresh!.Shipment.Status);

        var again = await admin.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move("Delivered"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        // The rejected move wrote nothing: still exactly one delivered event.
        var unchanged = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{order.Id}");
        Assert.Equal(fresh!.Events.Count, unchanged!.Events.Count);
        Assert.Single(unchanged.Events, e => e.Type == nameof(ShipmentEventType.Delivered));
    }

    [Fact]
    public async Task Paid_and_Accepted_orders_can_be_cancelled_with_an_origin_event()
    {
        var companyId = await CompanyIdAsync(0);
        var paid = await CreateOrderAsync(companyId, "OBK9000000111", OrderStatus.Paid);
        var accepted = await CreateOrderAsync(companyId, "OBK9000000112", OrderStatus.Accepted);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        foreach (var order in new[] { paid, accepted })
        {
            var response = await admin.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move("Cancelled"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var detail = await response.Content.ReadFromJsonAsync<ShipmentDetail>();
            Assert.Equal("Cancelled", detail!.Shipment.Status);
            Assert.Equal("İptal edildi", detail.Shipment.StatusText);

            var cancelled = Assert.Single(detail.Events, e => e.Type == nameof(ShipmentEventType.Cancelled));
            Assert.Equal("İptal edildi", cancelled.Title);
            Assert.Equal(order.FromCity, cancelled.CityName);
            Assert.Equal(order.FromStationName, cancelled.StationName);

            // The shared cancel semantics (IOrderCancellationService) also write the dummy refund of the total.
            var refund = Assert.Single(detail.Payments, p => p.Type == nameof(PaymentType.Refund));
            Assert.Equal(148.00m, refund.Amount);
            Assert.Equal("Succeeded", refund.Status);
        }
    }

    [Fact]
    public async Task A_second_cancellation_is_409_and_writes_nothing()
    {
        var companyId = await CompanyIdAsync(0);
        var order = await CreateOrderAsync(companyId, "OBK9000000121", OrderStatus.Paid);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var first = await admin.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move("Cancelled"));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await admin.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move("Cancelled"));

        // The second cancellation is rejected and writes nothing: no second cancelled event.
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var fresh = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{order.Id}");
        Assert.Equal("Cancelled", fresh!.Shipment.Status);
        Assert.Single(fresh.Events, e => e.Type == nameof(ShipmentEventType.Cancelled));
    }

    [Theory]
    [InlineData("Paid", "Delivered")]
    [InlineData("Accepted", "Delivered")]
    [InlineData("InTransit", "Delivered")]
    [InlineData("Delivered", "Cancelled")]
    [InlineData("ReadyForPickup", "Cancelled")]
    public async Task Transitions_outside_the_allowed_set_are_409(string from, string to)
    {
        var fromStatus = Enum.Parse<OrderStatus>(from);
        // OBK + 10 digits, unique per (from, to) pair.
        var tracking = $"OBK9{((int)fromStatus * 10 + (int)Enum.Parse<OrderStatus>(to)):D9}";
        var companyId = await CompanyIdAsync(1);
        var order = await CreateOrderAsync(companyId, tracking, fromStatus);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move(to));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.False(string.IsNullOrEmpty(problem!.Title));

        // Nothing changed.
        var detail = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{order.Id}");
        Assert.Equal(from, detail!.Shipment.Status);
    }

    [Fact]
    public async Task Unknown_status_name_is_a_validation_problem()
    {
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.PostAsJsonAsync("/api/admin/shipments/1/status", Move("Kargoda"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.True(problem!.Errors.ContainsKey("Status"));
    }

    [Fact]
    public async Task Another_companys_order_is_404_for_a_company_user()
    {
        var ownCompanyId = (await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword)).Login.User.CompanyId!.Value;
        var otherCompanyId = await CompanyIdAsync(2);
        Assert.NotEqual(ownCompanyId, otherCompanyId);
        var order = await CreateOrderAsync(otherCompanyId, "OBK9000000141", OrderStatus.ReadyForPickup);
        var (companyClient, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);

        var forbidden = await companyClient.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move("Delivered"));
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var allowed = await admin.PostAsJsonAsync($"/api/admin/shipments/{order.Id}/status", Move("Delivered"));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Status_endpoint_needs_a_token()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/admin/shipments/1/status", Move("Delivered"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
