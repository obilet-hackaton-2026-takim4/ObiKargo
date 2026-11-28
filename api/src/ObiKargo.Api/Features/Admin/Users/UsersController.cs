using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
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
public sealed class UsersController : ControllerBase
{
    [HttpGet("users")]
    public ActionResult<IReadOnlyList<AdminUserDto>> List([FromQuery] int? companyId) => Ok(SampleData.AdminUsers());

    [HttpPost("users")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<AdminUserDto> Create([FromBody] CreateAdminUserRequest request) =>
        StatusCode(StatusCodes.Status201Created, SampleData.AdminUsers()[1]);

    [HttpGet("roles")]
    public ActionResult<IReadOnlyList<RoleDto>> ListRoles() => Ok(SampleData.Roles());
}
