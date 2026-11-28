using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Companies;
using ObiKargo.Api.Features.Admin.Dashboard;
using ObiKargo.Api.Features.Admin.Reports;
using ObiKargo.Api.Features.Admin.Tickets;
using ObiKargo.Api.Features.Admin.Trips;
using ObiKargo.Api.Features.Admin.Users;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

/// <summary>Route templates, reports, dashboard, companies, users and tickets (C7, C10, C11). Fleet: FleetAdminTests.</summary>
public class AdminManagementTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<HttpClient> SignInAsync(string email, string? password = null)
    {
        var client = factory.CreateClient();
        password ??= email == DbSeeder.SiteAdminEmail ? ApiFactory.SiteAdminPassword : ApiFactory.CompanyPassword;
        var response = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int> CompanyIdAsync(int index) =>
        WithDbAsync(db => db.Companies.OrderBy(c => c.Id).Skip(index).Select(c => c.Id).FirstAsync());

    // ---- Trips -------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Route_templates_carry_real_station_ids()
    {
        var client = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var templates = await client.GetFromJsonAsync<List<RouteTemplate>>("/api/admin/trips/route-templates");
        Assert.NotNull(templates);
        Assert.NotEmpty(templates);
        var stationIds = await WithDbAsync(db => db.Stations.Select(s => s.Id).ToListAsync());
        Assert.All(templates.SelectMany(t => t.Stops), s => Assert.Contains(s.StationId, stationIds));
        Assert.All(templates, t => Assert.Equal(0, t.Stops[0].DistanceFromStartKm));
    }

    // ---- Reports and dashboard ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Daily_report_counts_only_the_company_orders()
    {
        var first = await CompanyIdAsync(0);
        var second = await CompanyIdAsync(1);
        await InsertOrderAsync(first, "OBKRPT0000001", 100m, extra: 20m);
        await InsertOrderAsync(second, "OBKRPT0000002", 300m, refund: 50m);

        var today = IstanbulTime.LocalDate(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var secondClient = await SignInAsync(DbSeeder.SecondCompanyAdminEmail);
        var secondRows = await secondClient.GetFromJsonAsync<List<DailyReportRow>>(
            $"/api/admin/reports/daily?from={today}&to={today}&companyId={first}&includeSimulated=false");
        var adminClient = await SignInAsync(DbSeeder.SiteAdminEmail);
        var adminSecondRows = await adminClient.GetFromJsonAsync<List<DailyReportRow>>(
            $"/api/admin/reports/daily?from={today}&to={today}&companyId={second}&includeSimulated=false");

        Assert.NotNull(secondRows);
        var row = Assert.Single(secondRows);
        Assert.Equal(adminSecondRows!.Single(), row);
        Assert.True(row.Refunds >= 50m);
        Assert.Equal(0m, row.ExtraCharges);
    }

    [Fact]
    public async Task Report_range_is_validated()
    {
        var client = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var response = await client.GetAsync("/api/admin/reports/daily?from=2026-11-20&to=2026-11-10");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Dashboard_hides_sections_the_user_cannot_open()
    {
        var staff = await SignInAsync(DbSeeder.CompanyStaffEmail);
        var summary = await staff.GetFromJsonAsync<DashboardSummary>("/api/admin/dashboard");
        Assert.NotNull(summary);
        Assert.NotNull(summary.Shipments);
        Assert.NotNull(summary.Trips);
        Assert.Null(summary.Last7Days);
        Assert.Null(summary.OpenTickets);

        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var full = await admin.GetFromJsonAsync<DashboardSummary>("/api/admin/dashboard");
        Assert.NotNull(full);
        Assert.Equal(7, full.Last7Days!.Count);
        Assert.NotNull(full.OpenTickets);
    }

    // ---- Companies ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Only_site_admins_manage_companies()
    {
        var company = await SignInAsync(DbSeeder.CompanyAdminEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await company.GetAsync("/api/admin/companies")).StatusCode);

        var admin = await SignInAsync(DbSeeder.SiteAdminEmail);
        var response = await admin.PostAsJsonAsync("/api/admin/companies", new SaveCompanyRequest { Name = "Çamlıbel Öztürk Seyahat" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CompanyDto>())!;
        Assert.Equal("camlibel-ozturk-seyahat", created.Slug);
        Assert.Equal(0, created.BusCount);

        var duplicate = await admin.PostAsJsonAsync("/api/admin/companies", new SaveCompanyRequest { Name = "Çamlıbel Öztürk Seyahat" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var update = await admin.PutAsJsonAsync($"/api/admin/companies/{created.Id}",
            new SaveCompanyRequest { Name = "Çamlıbel Seyahat", Phone = "+90 850 000 00 99", IsActive = false });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = (await update.Content.ReadFromJsonAsync<CompanyDto>())!;
        Assert.False(updated.IsActive);
        Assert.Equal("camlibel-ozturk-seyahat", updated.Slug);
    }

    // ---- Users -------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Company_admin_adds_users_only_to_its_own_company_and_cannot_grant_site_admin()
    {
        var first = await CompanyIdAsync(0);
        var second = await CompanyIdAsync(1);
        var client = await SignInAsync(DbSeeder.SecondCompanyAdminEmail);

        var siteAdmin = await client.PostAsJsonAsync("/api/admin/users", new CreateAdminUserRequest
        {
            FullName = "Yetki Avcısı", Email = "avci@example.com", Password = "Parola123!", Roles = [RoleNames.SiteAdmin],
        });
        Assert.Equal(HttpStatusCode.BadRequest, siteAdmin.StatusCode);

        var created = await client.PostAsJsonAsync("/api/admin/users", new CreateAdminUserRequest
        {
            FullName = "Yeni Personel", Email = "Yeni.Personel@example.com", Password = "Parola123!", CompanyId = first,
            Roles = [RoleNames.CompanyStaff],
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var user = (await created.Content.ReadFromJsonAsync<AdminUserDto>())!;
        Assert.Equal(second, user.CompanyId);
        Assert.Equal("yeni.personel@example.com", user.Email);

        // The new user can sign in with the password it was given.
        await SignInAsync("yeni.personel@example.com", "Parola123!");

        var users = await client.GetFromJsonAsync<List<AdminUserDto>>($"/api/admin/users?companyId={first}");
        Assert.NotNull(users);
        Assert.All(users, u => Assert.Equal(second, u.CompanyId));

        var roles = await client.GetFromJsonAsync<List<RoleDto>>("/api/admin/roles");
        Assert.DoesNotContain(roles!, r => r.IsSiteLevel);

        var foreignUser = await WithDbAsync(db => db.AdminUsers.Where(u => u.Email == DbSeeder.CompanyStaffEmail).Select(u => u.Id).FirstAsync());
        var foreign = await client.PutAsJsonAsync($"/api/admin/users/{foreignUser}/active", new SetUserActiveRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task Duplicate_email_is_a_conflict()
    {
        var client = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var response = await client.PostAsJsonAsync("/api/admin/users", new CreateAdminUserRequest
        {
            FullName = "Kopya", Email = DbSeeder.CompanyStaffEmail.ToUpperInvariant(), Password = "Parola123!", Roles = [RoleNames.CompanyStaff],
        });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---- Tickets -----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Tickets_are_scoped_and_resolving_needs_a_note()
    {
        var first = await CompanyIdAsync(0);
        var second = await CompanyIdAsync(1);
        var firstTicket = await InsertTicketAsync("DT-T00001", first);
        var secondTicket = await InsertTicketAsync("DT-T00002", second);
        var unassigned = await InsertTicketAsync("DT-T00003", null);

        var client = await SignInAsync(DbSeeder.SecondCompanyAdminEmail);
        var page = await client.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        Assert.NotNull(page);
        Assert.Contains(page.Items, t => t.Id == secondTicket);
        Assert.DoesNotContain(page.Items, t => t.Id == firstTicket || t.Id == unassigned);

        var foreign = await client.PutAsJsonAsync($"/api/admin/tickets/{firstTicket}", new UpdateTicketRequest { Status = "InProgress" });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        var noNote = await client.PutAsJsonAsync($"/api/admin/tickets/{secondTicket}", new UpdateTicketRequest { Status = "Resolved" });
        Assert.Equal(HttpStatusCode.BadRequest, noNote.StatusCode);

        var resolved = await client.PutAsJsonAsync($"/api/admin/tickets/{secondTicket}",
            new UpdateTicketRequest { Status = "Resolved", ResolutionNote = "Gönderi teslim edildi, bilgi verildi." });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        var ticket = (await resolved.Content.ReadFromJsonAsync<TicketDto>())!;
        Assert.Equal("Resolved", ticket.Status);
        Assert.NotNull(ticket.ResolvedAt);

        var admin = await SignInAsync(DbSeeder.SiteAdminEmail);
        var all = await admin.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100&search=DT-T0000");
        Assert.Equal(3, all!.Items.Count);
    }

    private async Task<int> InsertTicketAsync(string number, int? companyId) =>
        await WithDbAsync(async db =>
        {
            var ticket = new SupportTicket
            {
                TicketNumber = number,
                Source = TicketSource.ContactForm,
                Status = TicketStatus.Open,
                FullName = "Deniz Test",
                Email = "deniz@example.com",
                CompanyId = companyId,
                Subject = "Gecikme",
                Message = "Gönderim nerede?",
                CreatedAt = DateTime.UtcNow,
            };
            db.SupportTickets.Add(ticket);
            await db.SaveChangesAsync();
            return ticket.Id;
        });

    private async Task InsertOrderAsync(int companyId, string trackingNumber, decimal charge, decimal extra = 0m, decimal refund = 0m) =>
        await WithDbAsync(async db =>
        {
            var trip = await db.Trips.Include(t => t.Stops).Where(t => t.CompanyId == companyId).OrderBy(t => t.Id).FirstAsync();
            var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
            var now = DateTime.UtcNow;
            var order = new Order
            {
                TrackingNumber = trackingNumber,
                Customer = new Customer { FullName = "Rapor Test", Phone = "5550000000", Email = "rapor@example.com", CreatedAt = now },
                CompanyId = companyId,
                TripId = trip.Id,
                FromStopId = stops[0].Id,
                ToStopId = stops[^1].Id,
                Status = OrderStatus.Accepted,
                ReceiverFullName = "Alıcı Test",
                ReceiverPhone = "5550000001",
                DeclaredPrice = charge,
                TotalPrice = charge + extra - refund,
                KvkkAcceptedAt = now,
                TermsAcceptedAt = now,
                CreatedAt = now,
                Cargo = new Cargo { DeclaredKg = 5m, DeclaredDesi = 5m, ActualKg = 6m, ActualDesi = 5m },
            };
            order.Payments.Add(new Payment { Type = PaymentType.Charge, Status = PaymentStatus.Succeeded, Amount = charge, CreatedAt = now });
            if (extra > 0)
            {
                order.Payments.Add(new Payment { Type = PaymentType.ExtraCharge, Status = PaymentStatus.Succeeded, Amount = extra, CreatedAt = now });
            }

            if (refund > 0)
            {
                order.Payments.Add(new Payment { Type = PaymentType.Refund, Status = PaymentStatus.Succeeded, Amount = refund, CreatedAt = now });
            }

            db.Orders.Add(order);
            await db.SaveChangesAsync();
            return 0;
        });
}
