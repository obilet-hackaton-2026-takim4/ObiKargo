using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Buses;

public sealed record BusModelDto(
    int Id,
    string Brand,
    string Model,
    int SeatCount,
    decimal LuggageCapacityKg,
    decimal LuggageCapacityDesi);

public sealed record BusDto(
    int Id,
    int CompanyId,
    string CompanyName,
    string PlateNumber,
    BusModelDto Model,
    bool IsActive);

public sealed class SaveBusRequest
{
    /// <summary>Required for site administrators; ignored for company users.</summary>
    public int? CompanyId { get; set; }

    [Range(1, int.MaxValue)]
    public int BusModelId { get; set; }

    [Required, MaxLength(16)]
    public string PlateNumber { get; set; } = string.Empty;
}

/// <summary>Fleet management. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin")]
[Tags("Admin - Buses")]
public sealed class BusesController : ControllerBase
{
    [HttpGet("bus-models")]
    [Authorize]
    public ActionResult<IReadOnlyList<BusModelDto>> ListModels() => Ok(SampleData.BusModels());

    [HttpGet("buses")]
    [HasPermission(Permissions.BusesManage)]
    public ActionResult<IReadOnlyList<BusDto>> List([FromQuery] int? companyId) => Ok(SampleData.Buses());

    [HttpPost("buses")]
    [HasPermission(Permissions.BusesManage)]
    [ProducesResponseType<BusDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<BusDto> Create([FromBody] SaveBusRequest request)
    {
        // TODO(C): persist; plate numbers are unique.
        return StatusCode(StatusCodes.Status201Created, SampleData.Buses()[0]);
    }
}
