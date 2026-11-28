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
using ObiKargo.Api.Features.Admin.Tickets;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Support;

namespace ObiKargo.Api.Tests;

// C7: support tickets. Workstream C.

public class SupportTicketsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record TripInfo(int TripId, int FromStopId, int ToStopId);

    private sealed record Booked(int OrderId, string TrackingNumber);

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
        return new TripInfo(trip.Id, stops[0].Id, stops[^1].Id);
    }

    /// <summary>Books through the real A2 service so the ticket can be linked to an order with a company.</summary>
    private async Task<Booked> BookAsync(TripInfo trip)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var booking = scope.ServiceProvider.GetRequiredService<IOrderBookingService>();
        var result = await booking.BookAsync(new BookingRequest(
            trip.TripId, trip.FromStopId, trip.ToStopId, 5m, 9m, "Test kolisi",
            "Test Gönderen", "5550000001", "gonderen@example.com", "Test Alıcı", "5550000002", "4242"));
        Assert.True(result.Succeeded);
        return new Booked(result.Confirmation!.OrderId, result.Confirmation.TrackingNumber);
    }

    private static object TicketBody(string subject, string? trackingNumber = null) => new
    {
        fullName = "Deniz Aksoy",
        email = "deniz.aksoy@example.com",
        phone = "+90 555 000 00 01",
        trackingNumber,
        subject,
        message = "Gönderim hakkında bilgi almak istiyorum.",
    };

    [Fact]
    public async Task Creating_a_ticket_returns_a_DT_number_and_persists_it()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Gönderim gecikti"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TicketCreated>();
        Assert.NotNull(created);
        Assert.Matches(@"^DT-\d{6}$", created!.TicketNumber);

        var ticket = await QueryAsync(db => db.SupportTickets
            .AsNoTracking()
            .SingleAsync(t => t.TicketNumber == created.TicketNumber));
        Assert.Equal(TicketSource.ContactForm, ticket.Source);
        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Equal("Gönderim gecikti", ticket.Subject);
        Assert.Null(ticket.CompanyId);
        Assert.Null(ticket.OrderId);
        Assert.Null(ticket.TrackingNumber);
    }

    [Fact]
    public async Task A_known_tracking_number_links_the_ticket_to_the_orders_company()
    {
        var booked = await BookAsync(await FindTripAsync());
        var client = factory.CreateClient();

        // The lookup is case-insensitive: customers type whatever they read.
        var response = await client.PostAsJsonAsync(
            "/api/public/support/tickets", TicketBody("Kargo nerede", booked.TrackingNumber.ToLowerInvariant()));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TicketCreated>();
        var ticket = await QueryAsync(db => db.SupportTickets
            .AsNoTracking()
            .SingleAsync(t => t.TicketNumber == created!.TicketNumber));
        Assert.Equal(booked.OrderId, ticket.OrderId);
        Assert.NotNull(ticket.CompanyId);
        Assert.Equal(booked.TrackingNumber, ticket.TrackingNumber);
    }

    [Fact]
    public async Task An_unknown_tracking_number_is_a_validation_problem()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/public/support/tickets", TicketBody("Kargo nerede", "OBK0000000000"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.True(problem!.Errors.ContainsKey("TrackingNumber"));
    }

    [Fact]
    public async Task Company_users_see_only_their_companys_tickets_newest_first()
    {
        var firstCompanyId = await CompanyIdAsync(0);
        var secondCompanyId = await CompanyIdAsync(1);
        var firstBooked = await BookAsync(await FindTripAsync(firstCompanyId));
        var secondBooked = await BookAsync(await FindTripAsync(secondCompanyId));
        var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Firma1 eski", firstBooked.TrackingNumber));
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Firma1 yeni", firstBooked.TrackingNumber));
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Firma2", secondBooked.TrackingNumber));
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Baglı değil"));

        var (companyClient, companyLogin) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var page = await companyClient.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        Assert.NotEmpty(page!.Items);
        Assert.All(page.Items, t => Assert.Equal(companyLogin.User.CompanyId, t.CompanyId));
        Assert.DoesNotContain(page.Items, t => t.Subject == "Firma2");
        Assert.DoesNotContain(page.Items, t => t.Subject == "Baglı değil");
        Assert.Equal(["Firma1 yeni", "Firma1 eski"], page.Items.Select(t => t.Subject).ToList());

        var (secondClient, secondLogin) = await SignInAsync(DbSeeder.SecondCompanyAdminEmail, ApiFactory.CompanyPassword);
        var secondPage = await secondClient.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        Assert.All(secondPage!.Items, t => Assert.Equal(secondLogin.User.CompanyId, t.CompanyId));
        Assert.Contains(secondPage.Items, t => t.Subject == "Firma2");
    }

    [Fact]
    public async Task Site_admin_sees_every_ticket_and_can_filter_by_status()
    {
        var booked = await BookAsync(await FindTripAsync());
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Açık talep", booked.TrackingNumber));
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Çözülecek talep"));
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var all = await admin.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        var toResolve = all!.Items.Single(t => t.Subject == "Çözülecek talep");
        var resolved = await admin.PutAsJsonAsync(
            $"/api/admin/tickets/{toResolve.Id}", new { status = "Resolved", resolutionNote = "Müşteri bilgilendirildi." });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);

        var resolvedOnly = await admin.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?status=Resolved&pageSize=100");
        Assert.Contains(resolvedOnly!.Items, t => t.Subject == "Çözülecek talep");
        Assert.DoesNotContain(resolvedOnly.Items, t => t.Subject == "Açık talep");

        var openOnly = await admin.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?status=Open&pageSize=100");
        Assert.Contains(openOnly!.Items, t => t.Subject == "Açık talep");
        Assert.DoesNotContain(openOnly.Items, t => t.Subject == "Çözülecek talep");

        var invalid = await admin.GetAsync("/api/admin/tickets?status=Kapali");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Resolving_requires_a_note_and_stamps_ResolvedAt()
    {
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Notla çöz"));
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var all = await admin.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        var ticket = all!.Items.Single(t => t.Subject == "Notla çöz");

        var withoutNote = await admin.PutAsJsonAsync($"/api/admin/tickets/{ticket.Id}", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.BadRequest, withoutNote.StatusCode);
        var problem = await withoutNote.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problem!.Errors.ContainsKey("ResolutionNote"));

        var withNote = await admin.PutAsJsonAsync(
            $"/api/admin/tickets/{ticket.Id}", new { status = "Resolved", resolutionNote = "Kargo bulundu, müşteriye iletildi." });
        Assert.Equal(HttpStatusCode.OK, withNote.StatusCode);
        var dto = await withNote.Content.ReadFromJsonAsync<TicketDto>();
        Assert.Equal("Resolved", dto!.Status);
        Assert.Equal("Kargo bulundu, müşteriye iletildi.", dto.ResolutionNote);
        Assert.NotNull(dto.ResolvedAt);

        var persisted = await QueryAsync(db => db.SupportTickets.AsNoTracking().SingleAsync(t => t.Id == ticket.Id));
        Assert.Equal(TicketStatus.Resolved, persisted.Status);
        Assert.NotNull(persisted.ResolvedAt);
        Assert.Equal("Kargo bulundu, müşteriye iletildi.", persisted.ResolutionNote);
    }

    [Fact]
    public async Task Reopening_a_resolved_ticket_clears_ResolvedAt()
    {
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Yeniden aç"));
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var all = await admin.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        var ticket = all!.Items.Single(t => t.Subject == "Yeniden aç");
        await admin.PutAsJsonAsync(
            $"/api/admin/tickets/{ticket.Id}", new { status = "Resolved", resolutionNote = "Çözüldü sanılıyordu." });

        var reopened = await admin.PutAsJsonAsync($"/api/admin/tickets/{ticket.Id}", new { status = "InProgress" });

        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        var dto = await reopened.Content.ReadFromJsonAsync<TicketDto>();
        Assert.Equal("InProgress", dto!.Status);
        Assert.Null(dto.ResolvedAt);
        Assert.Equal("Çözüldü sanılıyordu.", dto.ResolutionNote);
    }

    [Fact]
    public async Task Other_companys_ticket_is_404_for_company_user()
    {
        var otherCompanyId = await CompanyIdAsync(1);
        var booked = await BookAsync(await FindTripAsync(otherCompanyId));
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/public/support/tickets", TicketBody("Yabancı firma", booked.TrackingNumber));
        var (companyClient, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var all = await admin.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        var ticket = all!.Items.Single(t => t.Subject == "Yabancı firma");

        var forbidden = await companyClient.PutAsJsonAsync(
            $"/api/admin/tickets/{ticket.Id}", new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);

        var allowed = await admin.PutAsJsonAsync(
            $"/api/admin/tickets/{ticket.Id}", new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Ticket_endpoints_need_a_token()
    {
        var response = await factory.CreateClient().GetAsync("/api/admin/tickets");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
