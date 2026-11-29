using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Tests;

/// <summary>
/// A6: the confirmation e-mail goes to the receiver as well when the order carries the receiver's address. Own
/// fixture with a recording e-mail sender; these tests change segment loads.
/// </summary>
public class OrderReceiverEmailTests(OrderReceiverEmailTests.Fixture fixture) : IClassFixture<OrderReceiverEmailTests.Fixture>
{
    private const string SenderEmail = "elif@example.com";
    private const string ReceiverEmail = "can@example.com";

    /// <summary>
    /// Keeps every delivered message. A delivery to <see cref="FailingAddresses"/> throws, like a rejected recipient.
    /// </summary>
    public sealed class RecordingEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public HashSet<string> FailingAddresses { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (FailingAddresses.Contains(message.To))
            {
                throw new InvalidOperationException("Recipient rejected.");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    public sealed class Fixture : ApiFactory
    {
        public RecordingEmailSender Email { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Email);
        }
    }

    /// <summary>A bookable trip from İstanbul to Ankara that leaves tomorrow.</summary>
    private async Task<TripSearchResult> TripAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var from = await db.Cities.Where(c => c.Name == "İstanbul").Select(c => c.Id).SingleAsync();
        var to = await db.Cities.Where(c => c.Name == "Ankara").Select(c => c.Id).SingleAsync();
        var day = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1);

        var url = FormattableString.Invariant(
            $"/api/public/trips/search?fromCityId={from}&toCityId={to}&date={day:yyyy-MM-dd}&kg=1&desi=1");
        var trips = await fixture.CreateClient().GetFromJsonAsync<List<TripSearchResult>>(url);
        return trips!.First();
    }

    /// <summary>The receiver as a client sends it; null leaves <c>email</c> out of the JSON, as clients that predate the field do.</summary>
    private static object Receiver(string? email) => email is null
        ? new { fullName = "Can Öztürk", phone = "5550000012" }
        : new { fullName = "Can Öztürk", phone = "5550000012", email };

    private static object OrderBody(TripSearchResult trip, object receiver) => new
    {
        tripId = trip.TripId,
        fromStopId = trip.FromStop.StopId,
        toStopId = trip.ToStop.StopId,
        cargo = new { kg = 1, desi = 1, description = "Koli" },
        sender = new { fullName = "Elif Yaman", phone = "5550000011", email = SenderEmail },
        receiver,
        payment = new { cardHolder = "Elif Yaman", cardNumber = "4242424242424242", expiry = "12/29", cvv = "123" },
        acceptances = new { kvkk = true, distanceSales = true, cargoTerms = true, measurementDifference = true },
    };

    private Task<HttpResponseMessage> PostOrderAsync(TripSearchResult trip, object receiver) =>
        fixture.CreateClient().PostAsJsonAsync("/api/public/orders", OrderBody(trip, receiver));

    /// <summary>Forgets the deliveries and the rejected addresses of earlier tests.</summary>
    private void ResetMailbox()
    {
        fixture.Email.Sent.Clear();
        fixture.Email.FailingAddresses.Clear();
    }

    private async Task<bool> IsStoredAsync(string trackingNumber)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Orders.AsNoTracking().AnyAsync(o => o.TrackingNumber == trackingNumber);
    }

    private async Task<int> OrderCountAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Orders.CountAsync();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>The first amount in the copy ("159,00 TL"): what both copies must state alike.</summary>
    private static string Price(string text) => Regex.Match(text, @"\d+,\d\d TL").Value;

    [Fact]
    public async Task Order_with_a_receiver_email_sends_each_of_them_a_copy_written_for_them()
    {
        var trip = await TripAsync();
        ResetMailbox();

        var response = await PostOrderAsync(trip, Receiver(ReceiverEmail));
        var confirmation = await response.Content.ReadFromJsonAsync<OrderConfirmation>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var senderCopy = Assert.Single(fixture.Email.Sent, m => m.To == SenderEmail);
        var receiverCopy = Assert.Single(fixture.Email.Sent, m => m.To == ReceiverEmail);
        Assert.Equal(2, fixture.Email.Sent.Count);

        Assert.Contains(confirmation!.TrackingNumber, receiverCopy.Subject);
        Assert.Contains(confirmation.TrackingNumber, receiverCopy.HtmlBody);

        // The receiver's copy opens with their own name and says who sent them the cargo (names are HTML-encoded in
        // the body, so "Ö" travels as an entity) ...
        var receiverText = WebUtility.HtmlDecode(receiverCopy.HtmlBody);
        var senderText = WebUtility.HtmlDecode(senderCopy.HtmlBody);
        Assert.Contains("Merhaba Can Öztürk,", receiverText);
        Assert.Contains("Elif Yaman size ObiKargo ile bir kargo gönderdi", receiverText);
        Assert.DoesNotContain("Merhaba Elif Yaman,", receiverText);

        // ... while the sender's copy is still the sender's text, word for word ...
        Assert.Contains("Merhaba Elif Yaman,", senderText);
        Assert.Contains("Kargo siparişiniz alındı ve ödemeniz onaylandı.", senderText);
        Assert.DoesNotContain("size ObiKargo ile bir kargo gönderdi", senderText);

        // ... and both carry the same facts of the order, except that the drop-off station is named from the
        // reader's side: the sender brings the parcel there, the receiver gets it from there.
        foreach (var copy in new[] { senderText, receiverText })
        {
            Assert.Contains(confirmation.TrackingNumber, copy);
            Assert.Contains("Can Öztürk", copy);
            Assert.Contains("1 kg, 1 desi", copy);
        }
        Assert.Equal(Price(senderText), Price(receiverText));
        Assert.Contains("TESLİM EDECEĞİNİZ İSTASYON", senderText);
        Assert.Contains("GÖNDERİLDİĞİ İSTASYON", receiverText);
        Assert.DoesNotContain("TESLİM EDECEĞİNİZ İSTASYON", receiverText);

        // Both copies carry the same facts as a plain-text alternative as well, worded for their reader.
        Assert.Contains(confirmation.TrackingNumber, senderCopy.TextBody);
        Assert.Contains(confirmation.TrackingNumber, receiverCopy.TextBody);
        Assert.Contains("Merhaba Elif Yaman,", senderCopy.TextBody);
        Assert.Contains("Merhaba Can Öztürk,", receiverCopy.TextBody);
        Assert.Contains("TESLİM EDECEĞİNİZ İSTASYON", senderCopy.TextBody);
        Assert.Contains("GÖNDERİLDİĞİ İSTASYON", receiverCopy.TextBody);

        // The closing lines speak to the reader too. The sender is told to bring the parcel and how a price
        // difference is settled; the receiver, who brings nothing and pays nothing, is told where to collect it.
        Assert.Contains("teslim istasyonuna getirin", senderCopy.HtmlBody);
        Assert.Contains("tartılıp ölçülür", senderCopy.HtmlBody);
        Assert.DoesNotContain("teslim istasyonuna getirin", receiverCopy.HtmlBody);
        Assert.DoesNotContain("tartılıp ölçülür", receiverCopy.HtmlBody);
        Assert.Contains("varış istasyonuna ulaştığında oradan teslim alabilirsiniz", receiverText);

        Assert.Equal($"ObiKargo siparişiniz alındı: {confirmation.TrackingNumber}", senderCopy.Subject);
        Assert.Equal($"Size ObiKargo ile bir kargo gönderildi: {confirmation.TrackingNumber}", receiverCopy.Subject);
    }

    [Theory]
    [InlineData("elif@example.com")]
    [InlineData("ELIF@example.com")]
    [InlineData("  Elif@Example.COM ")]
    public async Task Receiver_address_equal_to_the_sender_address_sends_exactly_one_message(string email)
    {
        var trip = await TripAsync();
        ResetMailbox();

        var response = await PostOrderAsync(trip, Receiver(email));

        // The sender already has everything a second copy would say.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var message = Assert.Single(fixture.Email.Sent);
        Assert.Equal(SenderEmail, message.To);
        Assert.Contains("Merhaba Elif Yaman,", WebUtility.HtmlDecode(message.HtmlBody));
    }

    [Fact]
    public async Task Receiver_email_is_trimmed_like_the_sender_address()
    {
        var trip = await TripAsync();
        ResetMailbox();

        var response = await PostOrderAsync(trip, Receiver($"  {ReceiverEmail} "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal([SenderEmail, ReceiverEmail], fixture.Email.Sent.Select(m => m.To));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Order_without_a_receiver_email_sends_exactly_one_message(string? email)
    {
        var trip = await TripAsync();
        ResetMailbox();

        var response = await PostOrderAsync(trip, Receiver(email));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var message = Assert.Single(fixture.Email.Sent);
        Assert.Equal(SenderEmail, message.To);
    }

    [Theory]
    [InlineData("can-degil")]
    [InlineData("can@@example.com")]
    public async Task Invalid_receiver_email_is_400_with_an_error_on_Receiver_Email(string email)
    {
        var trip = await TripAsync();
        ResetMailbox();
        var orders = await OrderCountAsync();

        var response = await PostOrderAsync(trip, Receiver(email));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await JsonAsync(response)).GetProperty("errors");
        Assert.Equal("E-posta geçerli bir e-posta adresi değil.", errors.GetProperty("Receiver.Email")[0].GetString());
        Assert.Equal(orders, await OrderCountAsync());
        Assert.Empty(fixture.Email.Sent);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task A_failing_delivery_never_undoes_the_order_or_skips_the_other_recipient(bool senderFails, bool receiverFails)
    {
        var trip = await TripAsync();
        ResetMailbox();
        if (senderFails)
        {
            fixture.Email.FailingAddresses.Add(SenderEmail);
        }
        if (receiverFails)
        {
            fixture.Email.FailingAddresses.Add(ReceiverEmail);
        }

        var response = await PostOrderAsync(trip, Receiver(ReceiverEmail));
        var confirmation = await response.Content.ReadFromJsonAsync<OrderConfirmation>();

        // The order is already committed when the mails go out, so it stands whatever the mailer does.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(await IsStoredAsync(confirmation!.TrackingNumber));

        // Each copy is tried on its own: one rejected address does not swallow the other.
        var delivered = new[] { (!senderFails, SenderEmail), (!receiverFails, ReceiverEmail) }
            .Where(copy => copy.Item1)
            .Select(copy => copy.Item2);
        Assert.Equal(delivered, fixture.Email.Sent.Select(m => m.To));
    }

    [Fact]
    public async Task Simulated_orders_send_nothing_even_with_a_receiver_email()
    {
        var trip = await TripAsync();
        ResetMailbox();
        await using var scope = fixture.Services.CreateAsyncScope();
        var booking = scope.ServiceProvider.GetRequiredService<IOrderBookingService>();

        // Control: the same request from a real customer puts two copies in the mailbox ...
        var real = await booking.BookAsync(new BookingRequest(
            trip.TripId, trip.FromStop.StopId, trip.ToStop.StopId, 1m, 1m, null,
            "Elif Yaman", "5550000011", SenderEmail, "Can Öztürk", "5550000012", "4242", ReceiverEmail: ReceiverEmail));
        Assert.True(real.Succeeded);
        Assert.Equal([SenderEmail, ReceiverEmail], fixture.Email.Sent.Select(m => m.To));
        ResetMailbox();

        // ... while the simulation job's order, which carries a receiver address as well, sends none.
        var simulated = await booking.BookAsync(new BookingRequest(
            trip.TripId, trip.FromStop.StopId, trip.ToStop.StopId, 1m, 1m, null,
            "Elif Yaman", "5550000011", SenderEmail, "Can Öztürk", "5550000012", null, IsSimulated: true,
            ReceiverEmail: ReceiverEmail));

        Assert.True(simulated.Succeeded);
        Assert.Empty(fixture.Email.Sent);
    }

    private async Task<(HttpClient Client, LoginResponse Login)> SignInAsync(string email, string password)
    {
        var client = fixture.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/auth/login",
            new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return (client, login);
    }

    /// <summary>The order row, so a test can look past what the HTTP layer shows.</summary>
    private async Task<Order> StoredOrderAsync(string trackingNumber)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Orders.AsNoTracking().SingleAsync(o => o.TrackingNumber == trackingNumber);
    }

    [Fact]
    public async Task The_order_stores_the_receiver_email_and_the_admin_detail_returns_it()
    {
        var trip = await TripAsync();
        ResetMailbox();

        var response = await PostOrderAsync(trip, Receiver(ReceiverEmail));
        var confirmation = await response.Content.ReadFromJsonAsync<OrderConfirmation>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // The stored row carries the trimmed address and the delivery outcome.
        var stored = await StoredOrderAsync(confirmation!.TrackingNumber);
        Assert.Equal(ReceiverEmail, stored.ReceiverEmail);
        Assert.Equal(ConfirmationEmailStatus.Sent, stored.ConfirmationEmailStatus);
        Assert.Equal("sent", confirmation.EmailStatus);

        // The admin detail shows both.
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var detail = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{confirmation.OrderId}");
        Assert.Equal(ReceiverEmail, detail!.ReceiverEmail);
        Assert.Equal("sent", detail.EmailStatus);
    }

    [Fact]
    public async Task A_rejected_address_records_the_failed_status()
    {
        var trip = await TripAsync();
        ResetMailbox();
        fixture.Email.FailingAddresses.Add(SenderEmail);
        fixture.Email.FailingAddresses.Add(ReceiverEmail);

        var response = await PostOrderAsync(trip, Receiver(ReceiverEmail));
        var confirmation = await response.Content.ReadFromJsonAsync<OrderConfirmation>();

        // Both copies were tried and both were rejected: the order stands and records the failure.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("failed", confirmation!.EmailStatus);
        var stored = await StoredOrderAsync(confirmation.TrackingNumber);
        Assert.Equal(ConfirmationEmailStatus.Failed, stored.ConfirmationEmailStatus);
    }
}
