using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Features.Search;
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
public sealed class TripsController(
    AppDbContext db,
    ICurrentUser currentUser,
    IOptions<CapacityOptions> capacityOptions,
    ISearchCache searchCache) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.TripsView)]
    public async Task<ActionResult<Paged<TripListItem>>> List([FromQuery] TripListQuery query, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(query.CompanyId);
        IQueryable<Trip> trips = db.Trips
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Company)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(t => t.Segments);

        if (companyId is { } scopedCompanyId)
        {
            trips = trips.Where(t => t.CompanyId == scopedCompanyId);
        }

        if (query.Date is { } day)
        {
            var (startUtc, endUtc) = IstanbulTime.DayRangeUtc(day);
            trips = trips.Where(t => t.DepartureAt >= startUtc && t.DepartureAt < endUtc);
        }

        var totalCount = await trips.CountAsync(ct);
        var page = await trips
            .OrderBy(t => t.DepartureAt)
            .ThenBy(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var items = page.Select(MapListItem).ToList();
        return Ok(new Paged<TripListItem>(items, query.Page, query.PageSize, totalCount));
    }

    [HttpGet("{id:int}")]
    [HasPermission(Permissions.TripsView)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TripDetail>> Get(int id, CancellationToken ct)
    {
        // A company user may only see its own trips; another company's trip is indistinguishable from a missing one.
        var companyId = currentUser.ScopeCompanyId(null);
        var trip = await LoadDetailAsync(id, companyId, ct);
        if (trip is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Sefer bulunamadı",
                detail: "Bu sefere ait bir kayıt yok.");
        }

        return Ok(MapDetail(trip));
    }

    /// <summary>Creates a trip with its stops and one segment per pair of consecutive stops.</summary>
    [HttpPost]
    [HasPermission(Permissions.TripsManage)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TripDetail>> Create([FromBody] CreateTripRequest request, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(request.CompanyId);
        if (companyId is null)
        {
            ModelState.AddModelError(nameof(request.CompanyId), "Site yöneticisi sefer için bir firma seçmelidir.");
            return ValidationProblem(ModelState);
        }

        var bus = await db.Buses
            .Include(b => b.BusModel)
            .SingleOrDefaultAsync(b => b.Id == request.BusId, ct);
        if (bus is null || bus.CompanyId != companyId || !bus.IsActive)
        {
            ModelState.AddModelError(nameof(request.BusId), "Otobüs bulunamadı, aktif değil veya bu firmaya ait değil.");
            return ValidationProblem(ModelState);
        }

        var stationIds = request.Stops.Select(s => s.StationId).ToList();
        var knownStationCount = await db.Stations
            .Where(s => stationIds.Contains(s.Id))
            .Select(s => s.Id)
            .Distinct()
            .CountAsync(ct);
        if (knownStationCount != stationIds.Distinct().Count())
        {
            ModelState.AddModelError(nameof(request.Stops), "Duraklarda bilinmeyen veya tekrar eden istasyon var.");
            return ValidationProblem(ModelState);
        }

        var first = request.Stops[0];
        var last = request.Stops[^1];
        if (first.ArrivalAt is not null || first.DepartureAt is null)
        {
            ModelState.AddModelError(nameof(request.Stops), "İlk durağın kalkış saati dolu, varış saati boş olmalıdır.");
            return ValidationProblem(ModelState);
        }
        if (last.DepartureAt is not null || last.ArrivalAt is null)
        {
            ModelState.AddModelError(nameof(request.Stops), "Son durağın varış saati dolu, kalkış saati boş olmalıdır.");
            return ValidationProblem(ModelState);
        }

        // A trip that has already left could never be sold or simulated; it would only sit in the list as "Planlandı".
        if (AsUtc(first.DepartureAt)!.Value <= DateTime.UtcNow)
        {
            ModelState.AddModelError(nameof(request.Stops), "Seferin kalkış saati gelecekte olmalıdır.");
            return ValidationProblem(ModelState);
        }

        DateTime? previousTime = null;
        for (var i = 0; i < request.Stops.Count; i++)
        {
            var stop = request.Stops[i];
            var arrival = AsUtc(stop.ArrivalAt);
            var departure = AsUtc(stop.DepartureAt);

            if (i > 0 && i < request.Stops.Count - 1 && (arrival is null || departure is null))
            {
                ModelState.AddModelError(nameof(request.Stops), "Ara durakların varış ve kalkış saatleri zorunludur.");
                return ValidationProblem(ModelState);
            }
            if (arrival is not null && departure is not null && departure.Value < arrival.Value)
            {
                ModelState.AddModelError(nameof(request.Stops), "Bir durakta kalkış saati varış saatinden önce olamaz.");
                return ValidationProblem(ModelState);
            }
            if (previousTime is not null && arrival is not null && arrival.Value < previousTime.Value)
            {
                ModelState.AddModelError(nameof(request.Stops), "Durak saatleri sefer sırasına göre ileri gitmelidir.");
                return ValidationProblem(ModelState);
            }
            previousTime = departure ?? arrival;

            if (i == 0 ? stop.DistanceFromStartKm != 0 : stop.DistanceFromStartKm <= request.Stops[i - 1].DistanceFromStartKm)
            {
                ModelState.AddModelError(nameof(request.Stops),
                    "Durak mesafeleri ilk durakta 0 ve sefer boyunca artan olmalıdır.");
                return ValidationProblem(ModelState);
            }
        }

        var trip = new Trip
        {
            CompanyId = companyId.Value,
            BusId = bus.Id,
            DepartureAt = AsUtc(first.DepartureAt)!.Value,
            ArrivalAt = AsUtc(last.ArrivalAt)!.Value,
            Status = TripStatus.Scheduled,
            IsSimulated = false,
            CreatedAt = DateTime.UtcNow,
        };

        for (var i = 0; i < request.Stops.Count; i++)
        {
            var stop = request.Stops[i];
            trip.Stops.Add(new TripStop
            {
                Sequence = i,
                StationId = stop.StationId,
                ArrivalAt = AsUtc(stop.ArrivalAt),
                DepartureAt = AsUtc(stop.DepartureAt),
                DistanceFromStartKm = stop.DistanceFromStartKm,
            });
        }

        // A company-created trip starts empty: no sold seats, no booked cargo on any segment.
        for (var i = 0; i < request.Stops.Count - 1; i++)
        {
            trip.Segments.Add(new TripSegment
            {
                Sequence = i,
                FromStop = trip.Stops[i],
                ToStop = trip.Stops[i + 1],
                SoldSeats = 0,
                CargoKg = 0m,
                CargoDesi = 0m,
            });
        }

        db.Trips.Add(trip);
        await db.SaveChangesAsync(ct);

        var created = await LoadDetailAsync(trip.Id, companyId, ct);
        return Created($"/api/admin/trips/{trip.Id}", created is null ? null : MapDetail(created));
    }

    /// <summary>Cancels a scheduled trip that carries no active cargo orders.</summary>
    [HttpPost("{id:int}/cancel")]
    [HasPermission(Permissions.TripsManage)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TripDetail>> Cancel(int id, CancellationToken ct)
    {
        var companyId = currentUser.ScopeCompanyId(null);
        var trip = await db.Trips
            .SingleOrDefaultAsync(t => t.Id == id && (companyId == null || t.CompanyId == companyId), ct);
        if (trip is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Sefer bulunamadı",
                detail: "Bu sefere ait bir kayıt yok.");
        }

        if (trip.Status != TripStatus.Scheduled)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Sefer iptal edilemez",
                detail: "Yalnızca planlanmış seferler iptal edilebilir.");
        }

        var hasActiveOrders = await db.Orders.AnyAsync(o => o.TripId == id && o.Status != OrderStatus.Cancelled, ct);
        if (hasActiveOrders)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Sefer iptal edilemez",
                detail: "Bu seferde iptal edilmemiş kargolar var.");
        }

        trip.Status = TripStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        // The customer search caches trips for a few seconds; a cancelled trip must not stay on sale in that window.
        searchCache.InvalidateTrip(id);

        var detail = await LoadDetailAsync(id, companyId, ct);
        return Ok(detail is null ? null : MapDetail(detail));
    }

    private async Task<Trip?> LoadDetailAsync(int id, int? companyId, CancellationToken ct) =>
        await db.Trips
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Company)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(t => t.Segments)
            .SingleOrDefaultAsync(t => t.Id == id && (companyId == null || t.CompanyId == companyId), ct);

    private static TripListItem MapListItem(Trip trip)
    {
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        var route = string.Join(" - ", stops.Select(s => s.Station.District.City.Name));
        var seatCount = trip.Bus.BusModel.SeatCount;

        return new TripListItem(
            trip.Id,
            trip.CompanyId,
            trip.Company.Name,
            trip.Bus.PlateNumber,
            $"{trip.Bus.BusModel.Brand} {trip.Bus.BusModel.Model}",
            route,
            trip.DepartureAt,
            trip.ArrivalAt,
            trip.Status.ToString(),
            stops.Count,
            seatCount > 0 ? (int)Math.Round(trip.Segments.Count > 0 ? trip.Segments.Max(s => s.SoldSeats) * 100m / seatCount : 0m) : 0,
            trip.Segments.Count > 0 ? trip.Segments.Max(s => s.CargoKg) : 0m,
            trip.Segments.Count > 0 ? trip.Segments.Max(s => s.CargoDesi) : 0m);
    }

    private TripDetail MapDetail(Trip trip)
    {
        var stops = trip.Stops
            .OrderBy(s => s.Sequence)
            .Select(s => new TripStopDetail(
                s.Id,
                s.Sequence,
                s.StationId,
                s.Station.Name,
                s.Station.District.City.Name,
                s.Station.District.Name,
                s.ArrivalAt,
                s.DepartureAt,
                s.DistanceFromStartKm))
            .ToList();

        var segments = trip.Segments
            .OrderBy(s => s.Sequence)
            .Select(s =>
            {
                // The one capacity rule of the project (Domain/Capacity/CapacityCalculator).
                var free = CapacityCalculator.FreeOnSegment(
                    trip.Bus.BusModel.LuggageCapacityKg,
                    trip.Bus.BusModel.LuggageCapacityDesi,
                    new SegmentLoad(s.SoldSeats, s.CargoKg, s.CargoDesi),
                    capacityOptions.Value);
                return new TripSegmentDetail(s.Sequence, s.SoldSeats, s.CargoKg, s.CargoDesi, free.Kg, free.Desi);
            })
            .ToList();

        return new TripDetail(MapListItem(trip), stops, segments);
    }

    /// <summary>Times arrive as UTC ISO strings; make the kind explicit so EF stores UTC.</summary>
    private static DateTime? AsUtc(DateTime? value) =>
        value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;
}
