using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Search;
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
public sealed class CompaniesController(AppDbContext db, ISearchCache searchCache, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CompanyDto>>> List(CancellationToken ct) =>
        Ok(await db.Companies.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CompanyDto(c.Id, c.Name, c.Slug, c.Phone, c.IsActive, c.Buses.Count, c.CreatedAt))
            .ToListAsync(ct));

    [HttpPost]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CompanyDto>> Create([FromBody] SaveCompanyRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var slug = Slugify(name);
        if (slug.Length == 0)
        {
            ModelState.AddModelError(nameof(request.Name), "Firma adı gerekli.");
            return ValidationProblem(ModelState);
        }

        if (await db.Companies.AnyAsync(c => c.Name == name || c.Slug == slug, ct))
        {
            return this.ConflictProblem("Firma kayıtlı", $"\"{name}\" adında bir firma zaten var.");
        }

        var company = new Company
        {
            Name = name,
            Slug = slug,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            IsActive = request.IsActive,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.Companies.Add(company);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, await MapAsync(company.Id, ct));
    }

    /// <summary>Renames, changes the phone or (de)activates. A passive company's trips disappear from the search.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CompanyDto>> Update(int id, [FromBody] SaveCompanyRequest request, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (company is null)
        {
            return this.NotFoundProblem("Firma bulunamadı", "Bu firmaya ait bir kayıt yok.");
        }

        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            ModelState.AddModelError(nameof(request.Name), "Firma adı gerekli.");
            return ValidationProblem(ModelState);
        }

        if (await db.Companies.AnyAsync(c => c.Id != id && c.Name == name, ct))
        {
            return this.ConflictProblem("Firma kayıtlı", $"\"{name}\" adında başka bir firma var.");
        }

        // The slug is a stable identifier and stays as it was created.
        company.Name = name;
        company.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        company.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        await AdminHelpers.InvalidateCompanyTripsAsync(db, searchCache, company.Id, clock.GetUtcNow().UtcDateTime, ct);
        return Ok(await MapAsync(company.Id, ct));
    }

    /// <summary>"Yeşil Vadi Seyahat" -> "yesil-vadi-seyahat".</summary>
    public static string Slugify(string name)
    {
        var lowered = name.Trim().ToLower(new CultureInfo("tr-TR"))
            .Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u').Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c');
        var builder = new StringBuilder();
        foreach (var ch in lowered.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(ch);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        return builder.ToString().Trim('-');
    }

    private async Task<CompanyDto> MapAsync(int id, CancellationToken ct) =>
        await db.Companies.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CompanyDto(c.Id, c.Name, c.Slug, c.Phone, c.IsActive, c.Buses.Count, c.CreatedAt))
            .SingleAsync(ct);
}
