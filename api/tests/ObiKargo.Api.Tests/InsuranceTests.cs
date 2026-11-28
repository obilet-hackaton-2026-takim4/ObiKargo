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
using ObiKargo.Api.Domain.Insurance;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Lookups;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Tracking;

namespace ObiKargo.Api.Tests;

/// <summary>A9: fixed-fee insurance bought at checkout, shown on tracking and in the admin shipment detail.</summary>
public class InsuranceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record TripInfo(int TripId, int FromStopId, int ToStopId);

    private async Task<TripInfo> FindTripAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trip = await db.Trips
            .Include(t => t.Stops)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > DateTime.UtcNow.AddHours(2))
            .OrderBy(t => t.DepartureAt)
            .FirstAsync();
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        return new TripInfo(trip.Id, stops[0].Id, stops[^1].Id);
    }

    private static object OrderBody(TripInfo trip, string[]? insurance) => new
    {
        tripId = trip.TripId,
        fromStopId = trip.FromStopId,
        toStopId = trip.ToStopId,
        cargo = new { kg = 2, desi = 2, description = "Koli" },
        sender = new { fullName = "Elif Yaman", phone = "5550000011", email = "elif@example.com" },
        receiver = new { fullName = "Can Öztürk", phone = "5550000012" },
        payment = new { cardHolder = "Elif Yaman", cardNumber = "4242424242424242", expiry = "12/29", cvv = "123" },
        acceptances = new { kvkk = true, distanceSales = true, cargoTerms = true, measurementDifference = true },
        insurance,
    };

    private async Task<HttpClient> AdminAsync()
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/admin/auth/login", new LoginRequest { Email = DbSeeder.SiteAdminEmail, Password = ApiFactory.SiteAdminPassword });
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    [Fact]
    public async Task Insurance_options_list_both_covers_with_fixed_fees()
    {
        var options = (await factory.CreateClient().GetFromJsonAsync<List<InsuranceOptionDto>>("/api/public/insurance-options"))!;

        Assert.Equal([InsuranceCatalog.Cancellation, InsuranceCatalog.Damage], options.Select(o => o.Code));
        Assert.All(options, o => Assert.True(o.Fee > 0));
        Assert.All(options, o => Assert.Equal("TRY", o.Currency));
    }

    [Fact]
    public async Task Insured_order_adds_the_fees_to_the_charge_and_shows_on_tracking_and_admin()
    {
        var trip = await FindTripAsync();
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/public/orders", OrderBody(trip, ["damage", "cancellation", "damage"]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = (await response.Content.ReadFromJsonAsync<OrderConfirmation>())!;
        var expectedFee = InsuranceCatalog.Products.Sum(p => p.Fee);
        Assert.Equal(expectedFee, confirmation.InsuranceFee);
        Assert.Equal(confirmation.CargoPrice + expectedFee, confirmation.TotalPrice);
        // Catalog order, duplicate dropped.
        Assert.Equal([InsuranceCatalog.Cancellation, InsuranceCatalog.Damage], confirmation.Insurance.Select(i => i.Code));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var order = await db.Orders.Include(o => o.Payments).SingleAsync(o => o.Id == confirmation.OrderId);
            Assert.Equal(confirmation.CargoPrice, order.DeclaredPrice);
            Assert.Equal(confirmation.TotalPrice, order.TotalPrice);
            Assert.Equal(confirmation.TotalPrice, Assert.Single(order.Payments).Amount);
        }

        var tracking = await factory.CreateClient()
            .GetFromJsonAsync<TrackingResult>($"/api/public/tracking/{confirmation.TrackingNumber}");
        Assert.Equal(2, tracking!.Insurance.Count);

        var admin = await AdminAsync();
        var detail = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{confirmation.OrderId}");
        Assert.True(detail!.Shipment.IsInsured);
        Assert.Equal(2, detail.Insurance.Count);

        var list = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?trackingNumber={confirmation.TrackingNumber}");
        Assert.True(Assert.Single(list!.Items).IsInsured);
    }

    [Fact]
    public async Task Order_without_insurance_is_not_insured()
    {
        var trip = await FindTripAsync();
        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/orders", OrderBody(trip, null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = (await response.Content.ReadFromJsonAsync<OrderConfirmation>())!;
        Assert.Equal(0m, confirmation.InsuranceFee);
        Assert.Equal(confirmation.CargoPrice, confirmation.TotalPrice);
        Assert.Empty(confirmation.Insurance);

        var tracking = await factory.CreateClient()
            .GetFromJsonAsync<TrackingResult>($"/api/public/tracking/{confirmation.TrackingNumber}");
        Assert.Empty(tracking!.Insurance);
    }

    [Fact]
    public async Task Unknown_insurance_code_is_a_validation_error()
    {
        var trip = await FindTripAsync();
        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/orders", OrderBody(trip, ["theft"]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("insurance", problem!.Errors.Keys);
    }

    [Fact]
    public async Task Measurement_reprices_the_cargo_and_keeps_the_insurance_fee_in_the_total()
    {
        var trip = await FindTripAsync();
        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/orders", OrderBody(trip, ["damage"]));
        var confirmation = (await response.Content.ReadFromJsonAsync<OrderConfirmation>())!;

        var admin = await AdminAsync();
        var measure = await admin.PostAsJsonAsync(
            $"/api/admin/shipments/{confirmation.OrderId}/measure", new MeasureRequest { ActualKg = 4, ActualDesi = 4 });
        Assert.Equal(HttpStatusCode.OK, measure.StatusCode);
        var settlement = (await measure.Content.ReadFromJsonAsync<MeasureResponse>())!;

        // The settlement is about the cargo only: declared price is the cargo price, not the insured total.
        Assert.Equal(confirmation.CargoPrice, settlement.DeclaredPrice);

        var detail = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{confirmation.OrderId}");
        Assert.Equal(settlement.ActualPrice + confirmation.InsuranceFee, detail!.Shipment.TotalPrice);
    }
}
