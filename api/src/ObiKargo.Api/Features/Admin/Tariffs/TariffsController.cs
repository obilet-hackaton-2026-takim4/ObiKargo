using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Tariffs;

/// <summary>Price = BaseFee + billable * PricePerUnit + billable * distanceKm * PricePerUnitKm, billable = max(kg, desi).</summary>
public sealed record TariffDto(
    int Id,
    int CompanyId,
    string CompanyName,
    string Name,
    decimal BaseFee,
    decimal PricePerUnit,
    decimal PricePerUnitKm,
    DateTime ValidFrom,
    bool IsActive);

public sealed class SaveTariffRequest
{
    /// <summary>Required for site administrators; ignored for company users.</summary>
    public int? CompanyId { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Range(0, 100000)]
    public decimal BaseFee { get; set; }

    [Range(0, 100000)]
    public decimal PricePerUnit { get; set; }

    [Range(0, 1000)]
    public decimal PricePerUnitKm { get; set; }

    public DateTime ValidFrom { get; set; }

    /// <summary>Activating a tariff deactivates the company's other tariffs: one active tariff per company.</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>Price lists entered by the companies. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin/tariffs")]
[Tags("Admin - Tariffs")]
[HasPermission(Permissions.TariffsManage)]
public sealed class TariffsController : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<TariffDto>> List([FromQuery] int? companyId) => Ok(SampleData.Tariffs());

    [HttpPost]
    [ProducesResponseType<TariffDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<TariffDto> Create([FromBody] SaveTariffRequest request) =>
        StatusCode(StatusCodes.Status201Created, SampleData.Tariffs()[0]);

    [HttpPut("{id:int}")]
    [ProducesResponseType<TariffDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<TariffDto> Update(int id, [FromBody] SaveTariffRequest request) => Ok(SampleData.Tariffs()[0]);
}
