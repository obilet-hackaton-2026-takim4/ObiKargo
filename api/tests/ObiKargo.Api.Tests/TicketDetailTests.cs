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

namespace ObiKargo.Api.Tests;

/// <summary>
/// Tickets could be listed and updated but not read one by one (gap 8). The detail endpoint answers with the list's
/// DTO and hides exactly what the list hides.
/// </summary>
public class TicketDetailTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_company_user_reads_a_ticket_of_their_own_company()
    {
        var companyId = await CompanyIdAsync(0);
        var ticketId = await InsertTicketAsync("DT-D00001", companyId);
        var client = await SignInAsync(DbSeeder.CompanyAdminEmail);

        var response = await client.GetAsync($"/api/admin/tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var ticket = await response.Content.ReadFromJsonAsync<TicketDto>();
        Assert.NotNull(ticket);
        Assert.Equal(ticketId, ticket!.Id);
        Assert.Equal("DT-D00001", ticket.TicketNumber);
        Assert.Equal("ContactForm", ticket.Source);
        Assert.Equal("Open", ticket.Status);
        Assert.Equal(companyId, ticket.CompanyId);
        Assert.False(string.IsNullOrWhiteSpace(ticket.CompanyName));
        Assert.Equal("Deniz Test", ticket.FullName);
        Assert.Equal("deniz@example.com", ticket.Email);
        Assert.Equal("+90 555 000 00 01", ticket.Phone);
        Assert.Equal("OBK2611280001", ticket.TrackingNumber);
        Assert.Equal("Gecikme", ticket.Subject);
        Assert.Equal("Gönderim nerede?", ticket.Message);
        Assert.Null(ticket.ResolutionNote);
        Assert.Null(ticket.ResolvedAt);

        // The same row the list gives, field for field.
        var page = await client.GetFromJsonAsync<Paged<TicketDto>>("/api/admin/tickets?pageSize=100");
        Assert.Equal(page!.Items.Single(t => t.Id == ticketId), ticket);
    }

    [Fact]
    public async Task Another_companys_ticket_is_404()
    {
        var ticketId = await InsertTicketAsync("DT-D00002", await CompanyIdAsync(1));
        var client = await SignInAsync(DbSeeder.CompanyAdminEmail);

        var response = await client.GetAsync($"/api/admin/tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Talep bulunamadı", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task A_ticket_without_a_company_is_hidden_from_company_users_and_open_to_site_admins()
    {
        var ticketId = await InsertTicketAsync("DT-D00003", null);

        var company = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var hidden = await company.GetAsync($"/api/admin/tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal("Talep bulunamadı", (await hidden.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);

        var admin = await SignInAsync(DbSeeder.SiteAdminEmail);
        var shown = await admin.GetAsync($"/api/admin/tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        var ticket = await shown.Content.ReadFromJsonAsync<TicketDto>();
        Assert.Equal(ticketId, ticket!.Id);
        Assert.Null(ticket.CompanyId);
        Assert.Null(ticket.CompanyName);
    }

    [Fact]
    public async Task An_unknown_ticket_is_404_even_for_a_site_admin()
    {
        var admin = await SignInAsync(DbSeeder.SiteAdminEmail);

        var response = await admin.GetAsync("/api/admin/tickets/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Talep bulunamadı", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task The_detail_needs_the_tickets_view_permission()
    {
        var ticketId = await InsertTicketAsync("DT-D00004", await CompanyIdAsync(0));
        var staff = await SignInAsync(DbSeeder.CompanyStaffEmail);

        var response = await staff.GetAsync($"/api/admin/tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_endpoint_needs_a_token()
    {
        var ticketId = await InsertTicketAsync("DT-D00005", null);

        var response = await factory.CreateClient().GetAsync($"/api/admin/tickets/{ticketId}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Task<int> CompanyIdAsync(int index) =>
        WithDbAsync(db => db.Companies.OrderBy(c => c.Id).Skip(index).Select(c => c.Id).FirstAsync());

    private Task<int> InsertTicketAsync(string number, int? companyId) =>
        WithDbAsync(async db =>
        {
            var ticket = new SupportTicket
            {
                TicketNumber = number,
                Source = TicketSource.ContactForm,
                Status = TicketStatus.Open,
                FullName = "Deniz Test",
                Email = "deniz@example.com",
                Phone = "+90 555 000 00 01",
                TrackingNumber = "OBK2611280001",
                CompanyId = companyId,
                Subject = "Gecikme",
                Message = "Gönderim nerede?",
                CreatedAt = DateTime.UtcNow,
            };
            db.SupportTickets.Add(ticket);
            await db.SaveChangesAsync();
            return ticket.Id;
        });

    private async Task<HttpClient> SignInAsync(string email)
    {
        var password = email == DbSeeder.SiteAdminEmail ? ApiFactory.SiteAdminPassword : ApiFactory.CompanyPassword;
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken);
        return client;
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
