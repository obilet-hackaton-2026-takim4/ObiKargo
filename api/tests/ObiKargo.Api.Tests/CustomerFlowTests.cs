using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;
using ObiKargo.Api.Features.Tracking;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The customer funnel end to end (A8): search, order, search again, track. Also the search cache (A7) and the
/// confirmation e-mail (A6). Own fixture with a recording e-mail sender.
/// </summary>
public class CustomerFlowTests(CustomerFlowTests.Fixture fixture) : IClassFixture<CustomerFlowTests.Fixture>
{
    public sealed class RecordingEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailMessage> Sent { get; } = new();
        public bool Fail { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (Fail)
            {
                throw new InvalidOperationException("SMTP is down.");
            }

            Sent.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    public sealed class Fixture : IAsyncLifetime
    {
        private readonly ApiFactory _root = new();

        public RecordingEmailSender Email { get; } = new();
        public WebApplicationFactory<Program> Factory { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            await _root.InitializeAsync();
            Factory = _root.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Email);
            }));
        }

        public async Task DisposeAsync()
        {
            await Factory.DisposeAsync();
            await _root.DisposeAsync();
        }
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

    private async Task<int> CityIdAsync(string name) =>
        await WithDbAsync(db => db.Cities.Where(c => c.Name == name).Select(c => c.Id).SingleAsync());

    private async Task<List<TripSearchResult>> SearchAsync(string from, string to, DateOnly date, decimal kg, decimal desi)
    {
        var url = FormattableString.Invariant(
            $"/api/public/trips/search?fromCityId={await CityIdAsync(from)}&toCityId={await CityIdAsync(to)}&date={date:yyyy-MM-dd}&kg={kg}&desi={desi}");
        var response = await fixture.Factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<TripSearchResult>>())!;
    }

    private static object OrderBody(TripSearchResult trip, decimal kg, decimal desi) => new
    {
        tripId = trip.TripId,
        fromStopId = trip.FromStop.StopId,
        toStopId = trip.ToStop.StopId,
        cargo = new { kg, desi, description = "Koli" },
        sender = new { fullName = "Elif Yaman", phone = "5550000011", email = "elif@example.com" },
        receiver = new { fullName = "Can Öztürk", phone = "5550000012" },
        payment = new { cardHolder = "Elif Yaman", cardNumber = "4242424242424242", expiry = "12/29", cvv = "123" },
        acceptances = new { kvkk = true, distanceSales = true, cargoTerms = true, measurementDifference = true },
    };

    private async Task<OrderConfirmation> OrderAsync(TripSearchResult trip, decimal kg, decimal desi)
    {
        var response = await fixture.Factory.CreateClient().PostAsJsonAsync("/api/public/orders", OrderBody(trip, kg, desi));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderConfirmation>())!;
    }

    [Fact]
    public async Task Search_order_search_again_and_track()
    {
        var day = Tomorrow;
        var before = (await SearchAsync("İstanbul", "Ankara", day, 15m, 20m)).First();

        var confirmation = await OrderAsync(before, 15m, 20m);
        Assert.Equal(before.Price, confirmation.TotalPrice);

        // The booking drops the cached search, so the next search already sees less room.
        var after = (await SearchAsync("İstanbul", "Ankara", day, 15m, 20m)).Single(r => r.TripId == before.TripId);
        Assert.Equal(before.AvailableKg - 15m, after.AvailableKg);
        Assert.Equal(before.AvailableDesi - 20m, after.AvailableDesi);

        var tracking = await fixture.Factory.CreateClient()
            .GetFromJsonAsync<TrackingResult>($"/api/public/tracking/{confirmation.TrackingNumber.ToLowerInvariant()}");
        Assert.Equal(nameof(OrderStatus.Paid), tracking!.Status);
        Assert.Equal(before.FromStop.StopId, tracking.From.StopId);
        Assert.Equal(before.ToStop.StopId, tracking.To.StopId);
        Assert.Equal(nameof(ShipmentEventType.OrderCreated), Assert.Single(tracking.Events).Type);
    }

    [Fact]
    public async Task Search_reuses_cached_trips_but_prices_each_parcel()
    {
        var day = Tomorrow.AddDays(1);
        var small = (await SearchAsync("İstanbul", "Bolu", day, 5m, 5m)).First();

        // A change written behind the services' back is not seen while the entry lives ...
        await WithDbAsync(async db =>
        {
            foreach (var segment in await db.TripSegments.Where(s => s.TripId == small.TripId).ToListAsync())
            {
                segment.CargoKg += 7m;
            }
            return 0;
        });
        var cached = (await SearchAsync("İstanbul", "Bolu", day, 20m, 5m)).Single(r => r.TripId == small.TripId);
        Assert.Equal(small.AvailableKg, cached.AvailableKg);
        // ... yet price and capacity filter are applied per request on the shared entry.
        Assert.True(cached.Price > small.Price);

        // ... and is seen once the trip is invalidated (what booking and measurement do).
        fixture.Factory.Services.GetRequiredService<ISearchCache>().InvalidateTrip(small.TripId);
        var fresh = (await SearchAsync("İstanbul", "Bolu", day, 20m, 5m)).Single(r => r.TripId == small.TripId);
        Assert.Equal(small.AvailableKg - 7m, fresh.AvailableKg);
    }

    [Fact]
    public async Task Order_sends_a_confirmation_to_the_sender_and_a_failing_mailer_does_not_undo_it()
    {
        var day = Tomorrow.AddDays(2);
        var trip = (await SearchAsync("İstanbul", "Ankara", day, 3m, 3m)).First();

        while (fixture.Email.Sent.TryDequeue(out _)) { }
        var confirmation = await OrderAsync(trip, 3m, 3m);

        var email = Assert.Single(fixture.Email.Sent, m => m.HtmlBody.Contains(confirmation.TrackingNumber));
        Assert.Equal("elif@example.com", email.To);
        Assert.Contains(confirmation.TrackingNumber, email.Subject);
        Assert.Contains(trip.FromStop.StationName, email.HtmlBody);
        Assert.Contains("Elif Yaman", email.HtmlBody);

        fixture.Email.Fail = true;
        try
        {
            var second = await OrderAsync(trip, 3m, 3m);
            var stored = await WithDbAsync(db => db.Orders.AnyAsync(o => o.TrackingNumber == second.TrackingNumber));
            Assert.True(stored);
        }
        finally
        {
            fixture.Email.Fail = false;
        }
    }

    [Fact]
    public async Task Simulated_orders_send_no_email()
    {
        var day = Tomorrow.AddDays(3);
        var trip = (await SearchAsync("İstanbul", "Ankara", day, 2m, 2m)).First();
        while (fixture.Email.Sent.TryDequeue(out _)) { }

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IOrderBookingService>().BookAsync(new BookingRequest(
            trip.TripId, trip.FromStop.StopId, trip.ToStop.StopId, 2m, 2m, null,
            "Simüle Gönderen", "5550000000", "sim@example.com", "Simüle Alıcı", "5550000001", null, IsSimulated: true));

        Assert.True(result.Succeeded);
        Assert.Empty(fixture.Email.Sent);
    }
}
