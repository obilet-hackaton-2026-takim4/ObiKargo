using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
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
public sealed class TariffsController(AppDbContext db, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TariffDto>>> List([FromQuery] int? companyId, CancellationToken ct)
    {
        var scopedCompanyId = currentUser.ScopeCompanyId(companyId);
        IQueryable<Tariff> tariffs = db.Tariffs
            .AsNoTracking()
            .Include(t => t.Company);
        if (scopedCompanyId is { } id)
        {
            tariffs = tariffs.Where(t => t.CompanyId == id);
        }

        var list = await tariffs
            .OrderByDescending(t => t.ValidFrom)
            .ThenByDescending(t => t.Id)
            .ToListAsync(ct);
        return Ok(list.Select(Map).ToList());
    }

    [HttpPost]
    [ProducesResponseType<TariffDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TariffDto>> Create([FromBody] SaveTariffRequest request, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(request.CompanyId);
        if (companyId is null)
        {
            ModelState.AddModelError(nameof(request.CompanyId), "Site yöneticisi tarife için bir firma seçmelidir.");
            return ValidationProblem(ModelState);
        }

        var tariff = new Tariff
        {
            CompanyId = companyId.Value,
            Name = request.Name.Trim(),
            BaseFee = request.BaseFee,
            PricePerUnit = request.PricePerUnit,
            PricePerUnitKm = request.PricePerUnitKm,
            ValidFrom = AsUtc(request.ValidFrom),
            IsActive = request.IsActive,
        };
        db.Tariffs.Add(tariff);

        if (tariff.IsActive)
        {
            await DeactivateOthersAsync(tariff.CompanyId, exceptId: null, ct);
        }

        await db.SaveChangesAsync(ct);
        await db.Entry(tariff).Reference(t => t.Company).LoadAsync(ct);
        return StatusCode(StatusCodes.Status201Created, Map(tariff));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<TariffDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TariffDto>> Update(int id, [FromBody] SaveTariffRequest request, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(request.CompanyId);
        var tariff = await db.Tariffs
            .Include(t => t.Company)
            .SingleOrDefaultAsync(t => t.Id == id && (companyId == null || t.CompanyId == companyId), ct);
        if (tariff is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Tarife bulunamadı",
                detail: "Bu tarifeye ait bir kayıt yok.");
        }

        tariff.Name = request.Name.Trim();
        tariff.BaseFee = request.BaseFee;
        tariff.PricePerUnit = request.PricePerUnit;
        tariff.PricePerUnitKm = request.PricePerUnitKm;
        tariff.ValidFrom = AsUtc(request.ValidFrom);
        tariff.IsActive = request.IsActive;

        if (tariff.IsActive)
        {
            await DeactivateOthersAsync(tariff.CompanyId, exceptId: tariff.Id, ct);
        }

        await db.SaveChangesAsync(ct);
        return Ok(Map(tariff));
    }

    /// <summary>One active tariff per company: activating one steps the others down.</summary>
    private async Task DeactivateOthersAsync(int companyId, int? exceptId, CancellationToken ct)
    {
        var others = await db.Tariffs
            .Where(t => t.CompanyId == companyId && t.IsActive && (exceptId == null || t.Id != exceptId))
            .ToListAsync(ct);
        foreach (var other in others)
        {
            other.IsActive = false;
        }
    }

    private static TariffDto Map(Tariff tariff) => new(
        tariff.Id,
        tariff.CompanyId,
        tariff.Company.Name,
        tariff.Name,
        tariff.BaseFee,
        tariff.PricePerUnit,
        tariff.PricePerUnitKm,
        tariff.ValidFrom,
        tariff.IsActive);

    /// <summary>Times arrive as UTC ISO strings; make the kind explicit so EF stores UTC.</summary>
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
