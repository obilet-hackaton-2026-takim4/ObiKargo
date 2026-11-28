using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Pricing;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Orders;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The measurement form should show the price difference before the clerk saves (C3). The preview endpoint computes
/// it with the same rules as the measurement and changes nothing: an order may be previewed any number of times.
/// </summary>
public class ShipmentMeasurePreviewTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record TripInfo(int TripId, int FromStopId, int ToStopId, int FromSequence, int ToSequence);

    [Fact]
    public async Task Preview_returns_the_settlement_and_changes_nothing()
    {
        var trip = await FindTripAsync();
        var orderId = await BookAsync(trip, 5m, 9m);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        // The journey's segments also carry the seeded load and other tests' orders, so compare before and after.
        var loadsBefore = await SegmentsAsync(trip);

        // Billable units are max(kg, desi): 9 declared against 12 measured, so the difference is an extra charge.
        var response = await admin.PostAsJsonAsync($"/api/admin/shipments/{orderId}/measure/preview", new MeasureRequest { ActualKg = 12m, ActualDesi = 9m });
        var body = await response.Content.ReadFromJsonAsync<MeasureResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = SettleFor(await GetOrderAsync(orderId), 12m, 9m);
        Assert.Equal(expected.ActualPrice, body!.ActualPrice);
        Assert.Equal(expected.Difference, body.PriceDifference);
        Assert.Equal(nameof(SettlementKind.ExtraCharge), body.Settlement);
        Assert.Equal(orderId, body.OrderId);

        var order = await GetOrderAsync(orderId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(order.DeclaredPrice, order.TotalPrice);
        Assert.Null(order.Cargo.ActualKg);
        Assert.Null(order.Cargo.PriceDifference);
        Assert.Single(order.Payments);
        Assert.Single(order.Events);
        Assert.Equal(loadsBefore, await SegmentsAsync(trip));
    }

    [Fact]
    public async Task Preview_matches_what_the_measurement_then_returns()
    {
        var orderId = await BookAsync(await FindTripAsync(), 5m, 9m);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var body = new MeasureRequest { ActualKg = 3m, ActualDesi = 4m };

        var preview = await (await admin.PostAsJsonAsync($"/api/admin/shipments/{orderId}/measure/preview", body)).Content.ReadFromJsonAsync<MeasureResponse>();
        var measured = await (await admin.PostAsJsonAsync($"/api/admin/shipments/{orderId}/measure", body)).Content.ReadFromJsonAsync<MeasureResponse>();

        Assert.Equal(preview, measured);
    }

    [Fact]
    public async Task Preview_follows_the_same_rules_as_the_measurement()
    {
        var ownCompanyId = (await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword)).Login.User.CompanyId!.Value;
        var orderId = await BookAsync(await FindTripAsync(ownCompanyId), 5m, 9m);
        var (companyClient, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var (otherCompanyClient, _) = await SignInAsync(DbSeeder.SecondCompanyAdminEmail, ApiFactory.CompanyPassword);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var url = $"/api/admin/shipments/{orderId}/measure/preview";
        var body = new MeasureRequest { ActualKg = 8m, ActualDesi = 9m };

        Assert.Equal(HttpStatusCode.OK, (await companyClient.PostAsJsonAsync(url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(url, new MeasureRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherCompanyClient.PostAsJsonAsync(url, body)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/admin/shipments/{orderId}/measure", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(url, body)).StatusCode);
    }

    private async Task<(HttpClient Client, LoginResponse Login)> SignInAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return (client, login);
    }

    private async Task<TripInfo> FindTripAsync(int? companyId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trip = await db.Trips
            .Include(t => t.Stops)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > DateTime.UtcNow && (companyId == null || t.CompanyId == companyId))
            .OrderBy(t => t.DepartureAt)
            .FirstOrDefaultAsync() ?? throw new InvalidOperationException("No bookable seeded trip.");
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        return new TripInfo(trip.Id, stops[0].Id, stops[^1].Id, stops[0].Sequence, stops[^1].Sequence);
    }

    /// <summary>Books through the real booking service so the order has a booked segment load, a tariff copy and a payment.</summary>
    private async Task<int> BookAsync(TripInfo trip, decimal kg, decimal desi)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var booking = scope.ServiceProvider.GetRequiredService<IOrderBookingService>();
        var result = await booking.BookAsync(new BookingRequest(
            trip.TripId, trip.FromStopId, trip.ToStopId, kg, desi, "Test kolisi",
            "Test Gönderen", "5550000001", "gonderen@example.com", "Test Alıcı", "5550000002", "4242"));
        Assert.True(result.Succeeded);
        return result.Confirmation!.OrderId;
    }

    private async Task<List<(decimal kg, decimal desi)>> SegmentsAsync(TripInfo trip)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TripSegments
            .Where(s => s.TripId == trip.TripId && s.Sequence >= trip.FromSequence && s.Sequence < trip.ToSequence)
            .OrderBy(s => s.Sequence)
            .Select(s => new ValueTuple<decimal, decimal>(s.CargoKg, s.CargoDesi))
            .ToListAsync();
    }

    private static PriceSettlement SettleFor(Order order, decimal actualKg, decimal actualDesi) =>
        PriceCalculator.Settle(
            new TariffRates(order.TariffBaseFee, order.TariffPricePerUnit, order.TariffPricePerUnitKm),
            order.Cargo.DeclaredKg, order.Cargo.DeclaredDesi, actualKg, actualDesi, order.DistanceKm);

    private async Task<Order> GetOrderAsync(int orderId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Orders
            .AsNoTracking()
            .Include(o => o.Cargo)
            .Include(o => o.Payments)
            .Include(o => o.Events)
            .SingleAsync(o => o.Id == orderId);
    }
}
