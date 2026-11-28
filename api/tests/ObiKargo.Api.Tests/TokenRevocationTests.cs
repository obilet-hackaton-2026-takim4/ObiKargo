using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

/// <summary>
/// Access tokens live for hours and carry the user's permissions inside them. Without a check on the way in,
/// deactivating a user changes nothing until the token expires.
/// </summary>
public class TokenRevocationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_deactivated_user_loses_access_at_once()
    {
        var client = await SignInAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/trips")).StatusCode);

        await SetActiveAsync(DbSeeder.CompanyAdminEmail, false);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/trips")).StatusCode);
    }

    [Fact]
    public async Task Reactivating_the_user_restores_the_same_token()
    {
        var client = await SignInAsync();
        await SetActiveAsync(DbSeeder.CompanyAdminEmail, false);
        await SetActiveAsync(DbSeeder.CompanyAdminEmail, true);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/trips")).StatusCode);
    }

    private async Task<HttpClient> SignInAsync()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = DbSeeder.CompanyAdminEmail, Password = ApiFactory.CompanyPassword });
        var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task SetActiveAsync(string email, bool isActive)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.AdminUsers.Where(u => u.Email == email).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, isActive));
    }
}
