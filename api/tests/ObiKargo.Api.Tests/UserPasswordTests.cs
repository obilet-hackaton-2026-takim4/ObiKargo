using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Users;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

/// <summary>
/// A panel user's password could not be changed once the user existed (gap 6). An administrator sets a new one
/// without knowing the old one; the company boundary is the same as for every other user action.
/// </summary>
public class UserPasswordTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string OriginalPassword = "Firma123!yeni";
    private const string NewPassword = "Sifre-yeni-42!";

    [Fact]
    public async Task A_company_admin_resets_the_password_of_a_staff_user_of_their_own_company()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}/password",
            new SetUserPasswordRequest { NewPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user.Email, OriginalPassword)).StatusCode);
    }

    [Fact]
    public async Task Another_company_admin_gets_404_and_the_password_is_unchanged()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);
        var other = await SignInAsync(DbSeeder.SecondCompanyAdminEmail);

        var response = await other.PutAsJsonAsync($"/api/admin/users/{user.Id}/password",
            new SetUserPasswordRequest { NewPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Kullanıcı bulunamadı", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, OriginalPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user.Email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task A_company_admin_cannot_reset_the_password_of_a_site_admin()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var siteAdminId = await WithDbAsync(db => db.AdminUsers.Where(u => u.Email == DbSeeder.SiteAdminEmail).Select(u => u.Id).FirstAsync());

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{siteAdminId}/password",
            new SetUserPasswordRequest { NewPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Kullanıcı bulunamadı", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(DbSeeder.SiteAdminEmail, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task A_site_admin_resets_the_password_of_a_user_of_any_company()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);
        var siteAdmin = await SignInAsync(DbSeeder.SiteAdminEmail);

        var response = await siteAdmin.PutAsJsonAsync($"/api/admin/users/{user.Id}/password",
            new SetUserPasswordRequest { NewPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user.Email, OriginalPassword)).StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kisa123")]
    public async Task A_missing_or_short_password_is_a_validation_problem_on_the_field(string? password)
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}/password",
            new SetUserPasswordRequest { NewPassword = password! });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["NewPassword"], problem!.Errors.Keys);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, OriginalPassword)).StatusCode);
    }

    [Fact]
    public async Task A_password_longer_than_200_characters_is_a_validation_problem_on_the_field()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}/password",
            new SetUserPasswordRequest { NewPassword = new string('a', 201) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["NewPassword"], problem!.Errors.Keys);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, OriginalPassword)).StatusCode);
    }

    [Fact]
    public async Task The_endpoint_needs_a_token()
    {
        var staffId = await WithDbAsync(db => db.AdminUsers.Where(u => u.Email == DbSeeder.CompanyStaffEmail).Select(u => u.Id).FirstAsync());

        var response = await factory.CreateClient().PutAsJsonAsync($"/api/admin/users/{staffId}/password",
            new SetUserPasswordRequest { NewPassword = NewPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(DbSeeder.CompanyStaffEmail, ApiFactory.CompanyPassword)).StatusCode);
    }

    private async Task<AdminUserDto> CreateStaffUserAsync(HttpClient admin)
    {
        var created = await admin.PostAsJsonAsync("/api/admin/users", new CreateAdminUserRequest
        {
            FullName = "Yeni Gişe Personeli",
            Email = $"gise-{Guid.NewGuid():N}@obikargo.test",
            Password = OriginalPassword,
            Roles = [RoleNames.CompanyStaff],
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<AdminUserDto>())!;
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        factory.CreateClient().PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });

    private async Task<HttpClient> SignInAsync(string email)
    {
        var password = email == DbSeeder.SiteAdminEmail ? ApiFactory.SiteAdminPassword : ApiFactory.CompanyPassword;
        var login = await LoginAsync(email, password);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken);
        return client;
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
