using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Search;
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

public sealed class SetBusActiveRequest
{
    /// <summary>False deactivates the bus: it can no longer be used for new trips.</summary>
    [Required]
    public bool? IsActive { get; set; }
}

/// <summary>Fleet management. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin")]
[Tags("Admin - Buses")]
public sealed class BusesController(AppDbContext db, ICurrentUser currentUser, ISearchCache searchCache) : ControllerBase
{
    [HttpGet("bus-models")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<BusModelDto>>> ListModels(CancellationToken ct)
    {
        var models = await db.BusModels
            .AsNoTracking()
            .OrderBy(m => m.Id)
            .Select(m => new BusModelDto(m.Id, m.Brand, m.Model, m.SeatCount, m.LuggageCapacityKg, m.LuggageCapacityDesi))
            .ToListAsync(ct);
        return Ok(models);
    }

    [HttpGet("buses")]
    [HasPermission(Permissions.BusesManage)]
    public async Task<ActionResult<IReadOnlyList<BusDto>>> List([FromQuery] int? companyId, CancellationToken ct)
    {
        var scopedCompanyId = currentUser.ScopeCompanyId(companyId);
        IQueryable<Bus> buses = db.Buses
            .AsNoTracking()
            .Include(b => b.Company)
            .Include(b => b.BusModel);
        if (scopedCompanyId is { } id)
        {
            buses = buses.Where(b => b.CompanyId == id);
        }

        var list = await buses.OrderBy(b => b.PlateNumber).ToListAsync(ct);
        return Ok(list.Select(Map).ToList());
    }

    [HttpPost("buses")]
    [HasPermission(Permissions.BusesManage)]
    [ProducesResponseType<BusDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BusDto>> Create([FromBody] SaveBusRequest request, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(request.CompanyId);
        if (companyId is null)
        {
            ModelState.AddModelError(nameof(request.CompanyId), "Site yöneticisi otobüs için bir firma seçmelidir.");
            return ValidationProblem(ModelState);
        }

        var model = await db.BusModels.SingleOrDefaultAsync(m => m.Id == request.BusModelId, ct);
        if (model is null)
        {
            ModelState.AddModelError(nameof(request.BusModelId), "Bilinmeyen otobüs modeli.");
            return ValidationProblem(ModelState);
        }

        // Plates are stored in one canonical form (upper case, single spaces) so the uniqueness check is stable.
        var plate = NormalizePlate(request.PlateNumber);
        var duplicate = await db.Buses.AnyAsync(b => b.PlateNumber == plate, ct);
        if (duplicate)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Bu plaka zaten kayıtlı",
                detail: "Aynı plaka ile ikinci bir otobüs eklenemez.");
        }

        var bus = new Bus
        {
            CompanyId = companyId.Value,
            BusModelId = model.Id,
            PlateNumber = plate,
            IsActive = true,
        };
        db.Buses.Add(bus);
        await db.SaveChangesAsync(ct);

        await db.Entry(bus).Reference(b => b.Company).LoadAsync(ct);
        await db.Entry(bus).Reference(b => b.BusModel).LoadAsync(ct);
        return StatusCode(StatusCodes.Status201Created, Map(bus));
    }

    /// <summary>Activates or deactivates a bus; a deactivated bus cannot be used for new trips.</summary>
    [HttpPost("buses/{id:int}/status")]
    [HasPermission(Permissions.BusesManage)]
    [ProducesResponseType<BusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusDto>> SetStatus(int id, [FromBody] SetBusActiveRequest request, CancellationToken ct)
    {
        if (request.IsActive is not { } isActive)
        {
            ModelState.AddModelError(nameof(request.IsActive), "Aktiflik değeri zorunludur.");
            return ValidationProblem(ModelState);
        }

        var companyId = currentUser.ScopeCompanyId(null);
        var bus = await db.Buses
            .Include(b => b.Company)
            .Include(b => b.BusModel)
            .SingleOrDefaultAsync(b => b.Id == id && (companyId == null || b.CompanyId == companyId), ct);
        if (bus is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Otobüs bulunamadı",
                detail: "Bu otobüse ait bir kayıt yok.");
        }

        bus.IsActive = isActive;
        await db.SaveChangesAsync(ct);

        // Search hides the trips of a passive bus (booking refuses them too), so cached results listing its
        // upcoming trips are out of date either way.
        var now = DateTime.UtcNow;
        var tripIds = await db.Trips
            .Where(t => t.BusId == bus.Id && t.Status == TripStatus.Scheduled && t.DepartureAt > now)
            .Select(t => t.Id)
            .ToListAsync(ct);
        foreach (var tripId in tripIds)
        {
            searchCache.InvalidateTrip(tripId);
        }

        return Ok(Map(bus));
    }

    private static BusDto Map(Bus bus) => new(
        bus.Id,
        bus.CompanyId,
        bus.Company.Name,
        bus.PlateNumber,
        new BusModelDto(bus.BusModel.Id, bus.BusModel.Brand, bus.BusModel.Model, bus.BusModel.SeatCount,
            bus.BusModel.LuggageCapacityKg, bus.BusModel.LuggageCapacityDesi),
        bus.IsActive);

    private static string NormalizePlate(string plate) =>
        string.Join(' ', plate.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
