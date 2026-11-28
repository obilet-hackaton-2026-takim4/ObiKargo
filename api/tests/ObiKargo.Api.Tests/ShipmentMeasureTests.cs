using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Pricing;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Tracking;

namespace ObiKargo.Api.Tests;

public class ShipmentMeasureTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record TripInfo(int TripId, int FromStopId, int ToStopId, int FromSequence, int ToSequence);

    private sealed record Booked(int OrderId, string TrackingNumber);

    private sealed record SegmentLoad(decimal Kg, decimal Desi);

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

    private async Task<TripInfo> FindTripAsync(int? companyId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trip = await db.Trips
            .Include(t => t.Stops)
            .Where(t => t.Status == TripStatus.Scheduled
                && t.DepartureAt > DateTime.UtcNow
                && (companyId == null || t.CompanyId == companyId))
            .OrderBy(t => t.DepartureAt)
            .FirstOrDefaultAsync() ?? throw new InvalidOperationException("No bookable seeded trip.");
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        return new TripInfo(trip.Id, stops[0].Id, stops[^1].Id, stops[0].Sequence, stops[^1].Sequence);
    }

    /// <summary>Books through the real A2 service so the order has a booked segment load, tariff copy and a payment.</summary>
    private async Task<Booked> BookAsync(TripInfo trip, decimal kg, decimal desi)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var booking = scope.ServiceProvider.GetRequiredService<IOrderBookingService>();
        var result = await booking.BookAsync(new BookingRequest(
            trip.TripId, trip.FromStopId, trip.ToStopId, kg, desi, "Test kolisi",
            "Test Gönderen", "5550000001", "gonderen@example.com", "Test Alıcı", "5550000002", "4242"));
        Assert.True(result.Succeeded);
        return new Booked(result.Confirmation!.OrderId, result.Confirmation.TrackingNumber);
    }

    private async Task<List<SegmentLoad>> SegmentsAsync(TripInfo trip)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.TripSegments
            .Where(s => s.TripId == trip.TripId && s.Sequence >= trip.FromSequence && s.Sequence < trip.ToSequence)
            .OrderBy(s => s.Sequence)
            .Select(s => new SegmentLoad(s.CargoKg, s.CargoDesi))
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

    [Fact]
    public async Task Higher_measurement_adds_an_extra_charge_and_accepts_the_order()
    {
        var trip = await FindTripAsync();
        var booked = await BookAsync(trip, 5m, 9m);
        var before = await SegmentsAsync(trip);
        var expected = SettleFor(await GetOrderAsync(booked.OrderId), 8m, 18m);
        Assert.Equal(SettlementKind.ExtraCharge, expected.Kind);
        var (admin, login) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 8m, actualDesi = 18m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<MeasureResponse>();
        Assert.Equal(booked.OrderId, body!.OrderId);
        Assert.Equal(expected.DeclaredPrice, body.DeclaredPrice);
        Assert.Equal(expected.ActualPrice, body.ActualPrice);
        Assert.Equal(expected.Difference, body.PriceDifference);
        Assert.Equal("ExtraCharge", body.Settlement);

        var order = await GetOrderAsync(booked.OrderId);
        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal(expected.ActualPrice, order.TotalPrice);
        Assert.Equal(8m, order.Cargo.ActualKg);
        Assert.Equal(18m, order.Cargo.ActualDesi);
        Assert.Equal(expected.Difference, order.Cargo.PriceDifference);
        Assert.NotNull(order.Cargo.MeasuredAt);
        Assert.Equal(login.User.Id, order.Cargo.MeasuredByAdminUserId);

        var extra = Assert.Single(order.Payments, p => p.Type == PaymentType.ExtraCharge);
        Assert.Equal(PaymentStatus.Succeeded, extra.Status);
        Assert.Equal(expected.Difference, extra.Amount);
        Assert.Equal("4242", extra.CardLast4);

        Assert.Single(order.Events, e => e.Type == ShipmentEventType.AcceptedAtStation);

        // A5 moved the reserved load to the real values on every segment of the journey.
        var after = await SegmentsAsync(trip);
        Assert.Equal(before.Select(s => s.Kg + 3m), after.Select(s => s.Kg));
        Assert.Equal(before.Select(s => s.Desi + 9m), after.Select(s => s.Desi));

        // The customer sees the difference on the public tracking page.
        var tracking = await factory.CreateClient()
            .GetFromJsonAsync<TrackingResult>($"/api/public/tracking/{booked.TrackingNumber}");
        Assert.Equal(8m, tracking!.Cargo.ActualKg);
        Assert.Equal(expected.Difference, tracking.Cargo.PriceDifference);
    }

    [Fact]
    public async Task Lower_measurement_adds_a_refund()
    {
        var trip = await FindTripAsync();
        var booked = await BookAsync(trip, 5m, 9m);
        var expected = SettleFor(await GetOrderAsync(booked.OrderId), 3m, 5m);
        Assert.Equal(SettlementKind.Refund, expected.Kind);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 3m, actualDesi = 5m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<MeasureResponse>();
        Assert.Equal("Refund", body!.Settlement);
        Assert.Equal(expected.Difference, body.PriceDifference);

        var order = await GetOrderAsync(booked.OrderId);
        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal(expected.ActualPrice, order.TotalPrice);
        var refund = Assert.Single(order.Payments, p => p.Type == PaymentType.Refund);
        Assert.Equal(Math.Abs(expected.Difference), refund.Amount);
    }

    [Fact]
    public async Task Equal_measurement_has_no_settlement_payment()
    {
        var trip = await FindTripAsync();
        var booked = await BookAsync(trip, 5m, 9m);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 5m, actualDesi = 9m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<MeasureResponse>();
        Assert.Equal("None", body!.Settlement);
        Assert.Equal(0m, body.PriceDifference);

        var order = await GetOrderAsync(booked.OrderId);
        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal(order.DeclaredPrice, order.TotalPrice);
        Assert.Single(order.Payments);
    }

    [Fact]
    public async Task Second_measurement_is_409_and_writes_nothing()
    {
        var trip = await FindTripAsync();
        var booked = await BookAsync(trip, 5m, 9m);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        // max(kg, desi) moves from 9 to 10, so the winning measurement really settles an extra charge.
        var first = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 6m, actualDesi = 10m });

        // Snapshot of the order right after the winning measurement, to compare with the rejected second call.
        var measured = await GetOrderAsync(booked.OrderId);

        var second = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 7m, actualDesi = 9m });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.False(string.IsNullOrEmpty(problem!.Title));

        // The second attempt wrote nothing: no second settlement payment, no second event, no price rewrite.
        var order = await GetOrderAsync(booked.OrderId);
        Assert.Equal(6m, order.Cargo.ActualKg);
        Assert.Equal(measured.TotalPrice, order.TotalPrice);
        Assert.Equal(measured.Payments.Count, order.Payments.Count);
        Assert.Equal(measured.Events.Count, order.Events.Count);
        Assert.Single(order.Payments, p => p.Type == PaymentType.ExtraCharge);
        Assert.Single(order.Events, e => e.Type == ShipmentEventType.AcceptedAtStation);
    }

    [Fact]
    public async Task Another_companys_order_is_404_for_a_company_user()
    {
        var ownCompanyId = (await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword)).Login.User.CompanyId!.Value;
        var otherCompanyId = await CompanyIdAsync(1);
        Assert.NotEqual(ownCompanyId, otherCompanyId);
        var trip = await FindTripAsync(otherCompanyId);
        var booked = await BookAsync(trip, 5m, 9m);
        var (companyClient, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);

        var forbidden = await companyClient.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 8m, actualDesi = 9m });
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var allowed = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 8m, actualDesi = 9m });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Zero_measurement_is_a_validation_problem()
    {
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.PostAsJsonAsync("/api/admin/shipments/1/measure", new { actualKg = 0m, actualDesi = 0m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.True(problem!.Errors.ContainsKey("ActualKg"));
    }

    [Fact]
    public async Task Measure_endpoint_needs_a_token()
    {
        var response = await factory.CreateClient()
            .PostAsJsonAsync("/api/admin/shipments/1/measure", new { actualKg = 1m, actualDesi = 0m });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Cancelling_after_a_measurement_releases_the_segment_load()
    {
        var trip = await FindTripAsync();
        var baseline = await SegmentsAsync(trip);
        var booked = await BookAsync(trip, 5m, 9m);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var measured = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/measure", new { actualKg = 8m, actualDesi = 18m });
        Assert.Equal(HttpStatusCode.OK, measured.StatusCode);

        // Accepted -> Cancelled is allowed and frees the real (measured) load via A5.
        var cancelled = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{booked.OrderId}/status", new { status = "Cancelled" });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        var after = await SegmentsAsync(trip);
        Assert.Equal(baseline.Select(s => s.Kg), after.Select(s => s.Kg));
        Assert.Equal(baseline.Select(s => s.Desi), after.Select(s => s.Desi));
    }
}
