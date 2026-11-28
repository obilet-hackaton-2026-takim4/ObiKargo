using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Common;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Trips;

public sealed class TripListQuery : PageQuery
{
    /// <summary>Local (Europe/Istanbul) departure day.</summary>
    public DateOnly? Date { get; set; }
    /// <summary>Ignored for company users (they always see their own company).</summary>
    public int? CompanyId { get; set; }
}

/// <param name="Route">Display text such as "İstanbul - Bolu - Ankara".</param>
/// <param name="SeatOccupancyPercent">Highest seat occupancy over the trip's segments.</param>
public sealed record TripListItem(
    int Id,
    int CompanyId,
    string CompanyName,
    string BusPlate,
    string BusModel,
    string Route,
    DateTime DepartureAt,
    DateTime ArrivalAt,
    string Status,
    int StopCount,
    int SeatOccupancyPercent,
    decimal BookedCargoKg,
    decimal BookedCargoDesi);

public sealed record TripStopDetail(
    int StopId,
    int Sequence,
    int StationId,
    string StationName,
    string CityName,
    string DistrictName,
    DateTime? ArrivalAt,
    DateTime? DepartureAt,
    int DistanceFromStartKm);

/// <param name="Sequence">Segment starts at the stop with this sequence.</param>
public sealed record TripSegmentDetail(
    int Sequence,
    int SoldSeats,
    decimal CargoKg,
    decimal CargoDesi,
    decimal FreeKg,
    decimal FreeDesi);

public sealed record TripDetail(
    TripListItem Trip,
    IReadOnlyList<TripStopDetail> Stops,
    IReadOnlyList<TripSegmentDetail> Segments);

public sealed class TripStopInput
{
    [Range(1, int.MaxValue)]
    public int StationId { get; set; }
    /// <summary>UTC. Omit for the first stop.</summary>
    public DateTime? ArrivalAt { get; set; }
    /// <summary>UTC. Omit for the last stop.</summary>
    public DateTime? DepartureAt { get; set; }
    [Range(0, 5000)]
    public int DistanceFromStartKm { get; set; }
}

public sealed class CreateTripRequest
{
    /// <summary>Required for site administrators; ignored for company users.</summary>
    public int? CompanyId { get; set; }

    [Range(1, int.MaxValue)]
    public int BusId { get; set; }

    /// <summary>At least two stops, in travel order.</summary>
    [Required, MinLength(2)]
    public List<TripStopInput> Stops { get; set; } = [];
}

/// <summary>Trip management for bus companies. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin/trips")]
[Tags("Admin - Trips")]
public sealed class TripsController(ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.TripsView)]
    public ActionResult<Paged<TripListItem>> List([FromQuery] TripListQuery query)
    {
        // TODO(C): real query, always filtered with currentUser.ScopeCompanyId(query.CompanyId).
        _ = currentUser.ScopeCompanyId(query.CompanyId);
        var items = SampleData.AdminTrips();
        return Ok(new Paged<TripListItem>(items, query.Page, query.PageSize, items.Count));
    }

    [HttpGet("{id:int}")]
    [HasPermission(Permissions.TripsView)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<TripDetail> Get(int id)
    {
        // TODO(C): 404 when the trip belongs to another company (do not reveal that it exists).
        return Ok(SampleData.AdminTripDetail());
    }

    /// <summary>Creates a trip with its stops and one segment per pair of consecutive stops.</summary>
    [HttpPost]
    [HasPermission(Permissions.TripsManage)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<TripDetail> Create([FromBody] CreateTripRequest request)
    {
        // TODO(C): validate bus ownership and stop times, create Trip + TripStops + TripSegments.
        var detail = SampleData.AdminTripDetail();
        return Created($"/api/admin/trips/{detail.Trip.Id}", detail);
    }
}
