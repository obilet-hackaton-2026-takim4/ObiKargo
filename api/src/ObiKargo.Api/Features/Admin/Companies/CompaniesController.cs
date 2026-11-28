using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Companies;

public sealed record CompanyDto(int Id, string Name, string Slug, string? Phone, bool IsActive, int BusCount, DateTime CreatedAt);

public sealed class SaveCompanyRequest
{
    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Bus companies. Site administrators only. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin/companies")]
[Tags("Admin - Companies")]
[SiteAdminOnly]
[HasPermission(Permissions.CompaniesManage)]
public sealed class CompaniesController : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<CompanyDto>> List() => Ok(SampleData.Companies());

    [HttpPost]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<CompanyDto> Create([FromBody] SaveCompanyRequest request) =>
        StatusCode(StatusCodes.Status201Created, SampleData.Companies()[0]);
}
