using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The e-mail status without a configured sender: the shared factory registers the log-only placeholder, so the
/// copy is only logged and the order records notAttempted. The sent and failed outcomes live in
/// <see cref="OrderReceiverEmailTests"/>, which swaps in a recording sender.
/// </summary>
public class OrderEmailStatusTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>A bookable trip from İstanbul to Ankara that leaves tomorrow.</summary>
    private async Task<TripSearchResult> TripAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var from = await db.Cities.Where(c => c.Name == "İstanbul").Select(c => c.Id).SingleAsync();
        var to = await db.Cities.Where(c => c.Name == "Ankara").Select(c => c.Id).SingleAsync();
        var day = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1);

        var url = FormattableString.Invariant(
            $"/api/public/trips/search?fromCityId={from}&toCityId={to}&date={day:yyyy-MM-dd}&kg=1&desi=1");
        var trips = await factory.CreateClient().GetFromJsonAsync<List<TripSearchResult>>(url);
        return trips!.First();
    }

    [Fact]
    public async Task Without_a_configured_sender_the_order_stays_notAttempted()
    {
        var trip = await TripAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/orders", new
        {
            tripId = trip.TripId,
            fromStopId = trip.FromStop.StopId,
            toStopId = trip.ToStop.StopId,
            cargo = new { kg = 1, desi = 1, description = "Koli" },
            sender = new { fullName = "Elif Yaman", phone = "5550000011", email = "elif@example.com" },
            receiver = new { fullName = "Can Öztürk", phone = "5550000012", email = "can@example.com" },
            payment = new { cardHolder = "Elif Yaman", cardNumber = "4242424242424242", expiry = "12/29", cvv = "123" },
            acceptances = new { kvkk = true, distanceSales = true, cargoTerms = true, measurementDifference = true },
        });
        var confirmation = await response.Content.ReadFromJsonAsync<OrderConfirmation>();

        // The log-only placeholder delivered nothing, so the send never really happened.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("notAttempted", confirmation!.EmailStatus);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Orders.AsNoTracking().SingleAsync(o => o.TrackingNumber == confirmation.TrackingNumber);
        Assert.Equal(ConfirmationEmailStatus.NotAttempted, stored.ConfirmationEmailStatus);
    }
}
