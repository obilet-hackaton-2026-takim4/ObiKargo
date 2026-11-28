using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Users;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

/// <summary>
/// Roles could only be set when a user was created (C11). Changing them afterwards follows the same limits: a
/// company user never sees or touches users of another company, and never hands out a site-level role.
/// </summary>
public class UserRoleTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_company_admin_changes_the_roles_of_a_user_of_their_own_company()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}/roles", new SetUserRolesRequest { Roles = [RoleNames.CompanyAdmin] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([RoleNames.CompanyAdmin], (await response.Content.ReadFromJsonAsync<AdminUserDto>())!.Roles);
        var listed = await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/admin/users");
        Assert.Equal([RoleNames.CompanyAdmin], listed!.Single(u => u.Id == user.Id).Roles);
    }

    [Fact]
    public async Task A_company_admin_cannot_touch_a_user_of_another_company()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);
        var other = await SignInAsync(DbSeeder.SecondCompanyAdminEmail);

        var response = await other.PutAsJsonAsync($"/api/admin/users/{user.Id}/roles", new SetUserRolesRequest { Roles = [RoleNames.CompanyAdmin] });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_company_admin_cannot_grant_a_site_role()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}/roles", new SetUserRolesRequest { Roles = [RoleNames.SiteAdmin] });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var listed = await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/admin/users");
        Assert.Equal([RoleNames.CompanyStaff], listed!.Single(u => u.Id == user.Id).Roles);
    }

    [Fact]
    public async Task An_unknown_role_is_rejected_and_nothing_changes()
    {
        var admin = await SignInAsync(DbSeeder.CompanyAdminEmail);
        var user = await CreateStaffUserAsync(admin);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}/roles", new SetUserRolesRequest { Roles = ["UydurmaRol"] });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var listed = await admin.GetFromJsonAsync<List<AdminUserDto>>("/api/admin/users");
        Assert.Equal([RoleNames.CompanyStaff], listed!.Single(u => u.Id == user.Id).Roles);
    }

    private async Task<AdminUserDto> CreateStaffUserAsync(HttpClient admin)
    {
        var created = await admin.PostAsJsonAsync("/api/admin/users", new CreateAdminUserRequest
        {
            FullName = "Yeni Gişe Personeli",
            Email = $"gise-{Guid.NewGuid():N}@obikargo.test",
            Password = "Firma123!yeni",
            Roles = [RoleNames.CompanyStaff],
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<AdminUserDto>())!;
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = ApiFactory.CompanyPassword });
        var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
