using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;

namespace ObiKargo.Api.Features.Lookups;

public sealed record CityDto(int Id, string Name);

public sealed record DistrictDto(int Id, string Name);

public sealed record StationDto(int Id, string Name, int CityId, string CityName, int DistrictId, string DistrictName);

/// <summary>Reference data for the search form. Owner: workstream A. Implemented for real (reads the seeded tables).</summary>
[ApiController]
[Route("api/public")]
[Tags("Public - Lookups")]
public sealed class LookupsController(AppDbContext db) : ControllerBase
{
    /// <summary>Cities that have at least one active station, i.e. cities a parcel can be sent from or to.</summary>
    [HttpGet("cities")]
    public async Task<IReadOnlyList<CityDto>> GetCities([FromQuery] bool all = false, CancellationToken ct = default)
    {
        var query = db.Cities.AsNoTracking();
        if (!all)
        {
            query = query.Where(c => c.Districts.Any(d => d.Stations.Any(s => s.IsActive)));
        }

        return await query.OrderBy(c => c.Name).Select(c => new CityDto(c.Id, c.Name)).ToListAsync(ct);
    }

    [HttpGet("cities/{cityId:int}/districts")]
    public async Task<IReadOnlyList<DistrictDto>> GetDistricts(int cityId, CancellationToken ct)
    {
        return await db.Districts.AsNoTracking()
            .Where(d => d.CityId == cityId)
            .OrderBy(d => d.Name)
            .Select(d => new DistrictDto(d.Id, d.Name))
            .ToListAsync(ct);
    }

    [HttpGet("stations")]
    public async Task<IReadOnlyList<StationDto>> GetStations([FromQuery] int? cityId, CancellationToken ct)
    {
        var query = db.Stations.AsNoTracking().Where(s => s.IsActive);
        if (cityId is { } id)
        {
            query = query.Where(s => s.District.CityId == id);
        }

        return await query
            .OrderBy(s => s.District.City.Name).ThenBy(s => s.Name)
            .Select(s => new StationDto(s.Id, s.Name, s.District.CityId, s.District.City.Name, s.DistrictId, s.District.Name))
            .ToListAsync(ct);
    }
}
