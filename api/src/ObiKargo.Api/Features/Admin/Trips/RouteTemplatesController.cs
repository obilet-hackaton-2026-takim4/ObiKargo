using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Trips;

/// <param name="MinutesFromStart">Driving time from the first stop to arrival at this stop, without waiting times.</param>
public sealed record RouteTemplateStop(
    int StationId,
    string StationName,
    string CityName,
    string DistrictName,
    int DistanceFromStartKm,
    int MinutesFromStart);

/// <summary>A ready-made route the trip form can start from. The form still sends explicit stops and times.</summary>
/// <param name="DwellMinutes">Suggested waiting time at each intermediate stop.</param>
public sealed record RouteTemplate(string Key, string Name, int DwellMinutes, IReadOnlyList<RouteTemplateStop> Stops);

/// <summary>Route templates for the trip form (the seeded timetable's routes). Owner: workstream C.</summary>
[ApiController]
[Route("api/admin/trips/route-templates")]
[Tags("Admin - Trips")]
public sealed class RouteTemplatesController(AppDbContext db) : ControllerBase
{
    /// <summary>Each route once, in its seeded direction, with real station ids. Routes with an unknown station are skipped.</summary>
    [HttpGet]
    [HasPermission(Permissions.TripsManage)]
    public async Task<ActionResult<IReadOnlyList<RouteTemplate>>> List(CancellationToken ct)
    {
        var stations = await db.Stations.AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new { s.Id, s.Name, District = s.District.Name, City = s.District.City.Name })
            .ToListAsync(ct);

        var byKey = new Dictionary<string, RouteTemplateStop>();
        foreach (var seed in SeedCatalog.Stations)
        {
            var match = stations.FirstOrDefault(s => s.City == seed.City && s.District == seed.District && s.Name == seed.Name);
            if (match is not null)
            {
                byKey[seed.Key] = new RouteTemplateStop(match.Id, match.Name, match.City, match.District, 0, 0);
            }
        }

        var templates = new List<RouteTemplate>();
        foreach (var route in SeedCatalog.Routes)
        {
            if (!route.Stops.All(s => byKey.ContainsKey(s.StationKey)))
            {
                continue;
            }

            var stops = route.Stops
                .Select(s => byKey[s.StationKey] with { DistanceFromStartKm = s.Km, MinutesFromStart = s.Minutes })
                .ToList();
            var name = $"{stops[0].CityName} - {stops[^1].CityName}";
            templates.Add(new RouteTemplate(route.Key, name, SeedCatalog.DwellMinutes, stops));
        }

        return Ok(templates);
    }
}
