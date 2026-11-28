using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Users;

public sealed record AdminUserDto(
    int Id,
    string FullName,
    string Email,
    int? CompanyId,
    string? CompanyName,
    IReadOnlyList<string> Roles,
    bool IsActive);

public sealed class SetUserActiveRequest
{
    /// <summary>False deactivates the user: it can no longer sign in.</summary>
    [Required]
    public bool? IsActive { get; set; }
}

public sealed class SetUserRolesRequest
{
    /// <summary>Replaces every role of the user with these. The limits that apply when creating a user apply here too.</summary>
    [Required, MinLength(1)]
    public List<string> Roles { get; set; } = [];
}

public sealed class SetUserPasswordRequest
{
    /// <summary>Replaces the user's password. From the next sign-in on, only this password works.</summary>
    [Required, MinLength(8), MaxLength(200)]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed record RoleDto(int Id, string Name, bool IsSiteLevel, IReadOnlyList<string> Permissions);

public sealed class CreateAdminUserRequest
{
    [Required, MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(200)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Null creates a site administrator (site administrators only). Company users can only create users for their own company.</summary>
    public int? CompanyId { get; set; }

    /// <summary>Role names. Site-level roles cannot be given to a company user.</summary>
    [Required, MinLength(1)]
    public List<string> Roles { get; set; } = [];
}

/// <summary>Back-office users and roles. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin")]
[Tags("Admin - Users")]
[HasPermission(Permissions.UsersManage)]
public sealed class UsersController(
    AppDbContext db,
    ICurrentUser currentUser,
    IPasswordHasher<AdminUser> hasher,
    TimeProvider clock) : ControllerBase
{
    /// <summary>Company users see their own company's users; site administrators see everyone (or one company).</summary>
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> List([FromQuery] int? companyId, CancellationToken ct)
    {
        var users = db.AdminUsers.AsNoTracking();
        if (currentUser.ScopeCompanyId(companyId) is { } scoped)
        {
            users = users.Where(u => u.CompanyId == scoped);
        }

        var rows = await Project(users.OrderBy(u => u.CompanyId == null ? 0 : 1).ThenBy(u => u.Company!.Name).ThenBy(u => u.FullName))
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("users")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> Create([FromBody] CreateAdminUserRequest request, CancellationToken ct)
    {
        // Company users always create users of their own company, whatever the body says.
        var companyId = currentUser.IsSiteAdmin ? request.CompanyId : currentUser.CompanyId;
        if (companyId is { } id && !await db.Companies.AnyAsync(c => c.Id == id, ct))
        {
            ModelState.AddModelError(nameof(request.CompanyId), "Firma bulunamadı.");
        }

        var roleNames = request.Roles.Select(r => r.Trim()).Where(r => r.Length > 0).Distinct().ToList();
        var roles = await db.Roles.Where(r => roleNames.Contains(r.Name)).ToListAsync(ct);
        if (roles.Count != roleNames.Count || roles.Count == 0)
        {
            ModelState.AddModelError(nameof(request.Roles), "Geçerli bir rol seçin.");
        }
        else if (companyId is null && roles.Any(r => !r.IsSiteLevel))
        {
            ModelState.AddModelError(nameof(request.Roles), "Firmaya bağlı olmayan kullanıcıya yalnızca site rolleri verilebilir.");
        }
        else if (companyId is not null && roles.Any(r => r.IsSiteLevel))
        {
            ModelState.AddModelError(nameof(request.Roles), "Firma kullanıcısına site yöneticisi rolü verilemez.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.AdminUsers.AnyAsync(u => u.Email == email, ct))
        {
            return this.ConflictProblem("E-posta kayıtlı", "Bu e-posta adresiyle bir kullanıcı zaten var.");
        }

        var user = new AdminUser
        {
            Email = email,
            FullName = request.FullName.Trim(),
            CompanyId = companyId,
            PasswordHash = string.Empty,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
            Roles = roles.Select(r => new AdminUserRole { RoleId = r.Id }).ToList(),
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.AdminUsers.Add(user);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, await Project(db.AdminUsers.Where(u => u.Id == user.Id)).SingleAsync(ct));
    }

    /// <summary>Activates or deactivates a user. A passive user cannot sign in. Users cannot deactivate themselves.</summary>
    [HttpPut("users/{id:int}/active")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> SetActive(int id, [FromBody] SetUserActiveRequest request, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(null);
        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.Id == id && (companyId == null || u.CompanyId == companyId), ct);
        if (user is null)
        {
            return this.NotFoundProblem("Kullanıcı bulunamadı", "Bu kullanıcıya ait bir kayıt yok.");
        }

        if (user.Id == currentUser.UserId && request.IsActive == false)
        {
            return this.ConflictProblem("İşlem yapılamaz", "Kendi hesabınızı pasife alamazsınız.");
        }

        user.IsActive = request.IsActive!.Value;
        await db.SaveChangesAsync(ct);
        return Ok(await Project(db.AdminUsers.Where(u => u.Id == user.Id)).SingleAsync(ct));
    }

    /// <summary>
    /// Replaces a user's roles. Company users can only change users of their own company, another company's user is
    /// a 404 like a missing one, and a site-level role can never be given to a company user.
    /// </summary>
    [HttpPut("users/{id:int}/roles")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDto>> SetRoles(int id, [FromBody] SetUserRolesRequest request, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(null);
        var user = await db.AdminUsers
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == id && (companyId == null || u.CompanyId == companyId), ct);
        if (user is null)
        {
            return this.NotFoundProblem("Kullanıcı bulunamadı", "Bu kullanıcıya ait bir kayıt yok.");
        }

        var roleNames = request.Roles.Select(r => r.Trim()).Where(r => r.Length > 0).Distinct().ToList();
        var roles = await db.Roles.Where(r => roleNames.Contains(r.Name)).ToListAsync(ct);
        if (roles.Count != roleNames.Count || roles.Count == 0)
        {
            ModelState.AddModelError(nameof(request.Roles), "Geçerli bir rol seçin.");
        }
        else if (user.CompanyId is null && roles.Any(r => !r.IsSiteLevel))
        {
            ModelState.AddModelError(nameof(request.Roles), "Firmaya bağlı olmayan kullanıcıya yalnızca site rolleri verilebilir.");
        }
        else if (user.CompanyId is not null && roles.Any(r => r.IsSiteLevel))
        {
            ModelState.AddModelError(nameof(request.Roles), "Firma kullanıcısına site yöneticisi rolü verilemez.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        user.Roles.Clear();
        user.Roles.AddRange(roles.Select(r => new AdminUserRole { RoleId = r.Id }));
        await db.SaveChangesAsync(ct);
        return Ok(await Project(db.AdminUsers.Where(u => u.Id == user.Id)).SingleAsync(ct));
    }

    /// <summary>
    /// Sets a new password for a user without asking for the old one: the reset an administrator does when someone
    /// forgets it. Company users can only reset users of their own company, another company's user is a 404 like a
    /// missing one. Tokens issued before the change stay valid: the password is not part of them.
    /// </summary>
    [HttpPut("users/{id:int}/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetPassword(int id, [FromBody] SetUserPasswordRequest request, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(null);
        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.Id == id && (companyId == null || u.CompanyId == companyId), ct);
        if (user is null)
        {
            return this.NotFoundProblem("Kullanıcı bulunamadı", "Bu kullanıcıya ait bir kayıt yok.");
        }

        user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Roles the current user may assign: company users never see site-level roles.</summary>
    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> ListRoles(CancellationToken ct)
    {
        var roles = db.Roles.AsNoTracking();
        if (!currentUser.IsSiteAdmin)
        {
            roles = roles.Where(r => !r.IsSiteLevel);
        }

        return Ok(await roles
            .OrderByDescending(r => r.IsSiteLevel).ThenBy(r => r.Id)
            .Select(r => new RoleDto(r.Id, r.Name, r.IsSiteLevel, r.Permissions.Select(p => p.Permission.Key).ToList()))
            .ToListAsync(ct));
    }

    private static IQueryable<AdminUserDto> Project(IQueryable<AdminUser> users) =>
        users.Select(u => new AdminUserDto(
            u.Id,
            u.FullName,
            u.Email,
            u.CompanyId,
            u.Company != null ? u.Company.Name : null,
            u.Roles.Select(r => r.Role.Name).ToList(),
            u.IsActive));
}
