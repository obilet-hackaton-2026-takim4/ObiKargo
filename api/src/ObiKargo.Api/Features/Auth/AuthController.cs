using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Auth;

public sealed class LoginRequest
{
    [Required, EmailAddress, MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Password { get; set; } = string.Empty;
}

/// <param name="CompanyId">Null for site administrators.</param>
/// <param name="Permissions">Permission keys; the admin app draws its menu and guards its routes from this list.</param>
public sealed record MeResponse(
    int Id,
    string FullName,
    string Email,
    int? CompanyId,
    string? CompanyName,
    bool IsSiteAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public sealed record LoginResponse(string AccessToken, DateTime ExpiresAt, MeResponse User);

/// <summary>Back-office sign-in. Owner: workstream C. Implemented for real against the seeded users.</summary>
[ApiController]
[Route("api/admin/auth")]
[Tags("Admin - Auth")]
public sealed class AuthController(
    AppDbContext db,
    ITokenService tokens,
    IPasswordHasher<AdminUser> hasher,
    ICurrentUser currentUser) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.AdminUsers.Include(u => u.Company).SingleOrDefaultAsync(u => u.Email == email, ct);

        // Same answer for "no such user", "inactive" and "wrong password" so the endpoint does not reveal which e-mails exist.
        if (user is null || !user.IsActive ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "E-posta veya şifre hatalı");
        }

        var me = await BuildMeAsync(user, ct);
        var (token, expiresAt) = tokens.CreateToken(user, me.Roles, me.Permissions);
        return Ok(new LoginResponse(token, expiresAt, me));
    }

    /// <summary>Current user with fresh roles and permissions from the database.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MeResponse>> Me(CancellationToken ct)
    {
        var user = await db.AdminUsers.Include(u => u.Company).SingleOrDefaultAsync(u => u.Id == currentUser.UserId, ct);
        if (user is null || !user.IsActive)
        {
            return Unauthorized();
        }

        return Ok(await BuildMeAsync(user, ct));
    }

    private async Task<MeResponse> BuildMeAsync(AdminUser user, CancellationToken ct)
    {
        var roles = await db.AdminUserRoles
            .Where(ur => ur.AdminUserId == user.Id)
            .Select(ur => ur.Role.Name)
            .OrderBy(n => n)
            .ToListAsync(ct);

        var permissions = await db.AdminUserRoles
            .Where(ur => ur.AdminUserId == user.Id)
            .SelectMany(ur => ur.Role.Permissions.Select(rp => rp.Permission.Key))
            .Distinct()
            .OrderBy(k => k)
            .ToListAsync(ct);

        return new MeResponse(
            user.Id,
            user.FullName,
            user.Email,
            user.CompanyId,
            user.Company?.Name,
            user.CompanyId is null,
            roles,
            permissions);
    }
}
