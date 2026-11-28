using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Domain.Pricing;

namespace ObiKargo.Api.Features.Search;

/// <inheritdoc />
public sealed class TripSearchService(
    AppDbContext db,
    IOptions<CapacityOptions> capacityOptions,
    TimeProvider clock,
    ISearchCache cache)
    : ITripSearchService
{
    private const string Currency = "TRY";

    public async Task<IReadOnlyList<TripSearchResult>> SearchAsync(TripSearchQuery query, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var (dayStart, dayEnd) = IstanbulTime.DayRangeUtc(query.Date);
        var fromCityId = query.FromCityId;
        var toCityId = query.ToCityId;

        // Trips and tariffs are cached per (from, to, day) for a few seconds; capacity and price are worked out below on
        // every call, so different kg/desi values share one entry. A booking on a listed trip drops the entry.
        var (trips, tariffs) = await cache.GetOrCreateAsync(
            $"{fromCityId}:{toCityId}:{query.Date:yyyy-MM-dd}",
            () => LoadCandidatesAsync(fromCityId, toCityId, dayStart, dayEnd, now, ct),
            candidates => candidates.Trips.Select(t => t.Id));

        var options = capacityOptions.Value;
        var results = new List<TripSearchResult>();
        foreach (var trip in trips)
        {
            if (!tariffs.TryGetValue(trip.CompanyId, out var tariff))
            {
                continue;
            }

            var journey = FindJourney(trip, fromCityId, toCityId);
            if (journey is null)
            {
                continue;
            }

            var boardingAt = journey.From.DepartureAt!.Value;
            if (boardingAt < dayStart || boardingAt >= dayEnd || boardingAt <= now)
            {
                continue;
            }

            var free = journey.FreeCapacity(options);
            if (!free.CanFit(query.Kg, query.Desi))
            {
                continue;
            }

            var price = PriceCalculator.Calculate(
                new TariffRates(tariff.BaseFee, tariff.PricePerUnit, tariff.PricePerUnitKm),
                query.Kg,
                query.Desi,
                journey.DistanceKm);

            var stops = trip.Stops
                .Where(s => s.Sequence >= journey.From.Sequence && s.Sequence <= journey.To.Sequence)
                .OrderBy(s => s.Sequence)
                .Select(s => s.ToStopInfo())
                .ToList();

            results.Add(new TripSearchResult(
                trip.Id,
                new CompanyRef(trip.Company.Id, trip.Company.Name),
                new BusRef(trip.Bus.BusModel.Brand, trip.Bus.BusModel.Model),
                stops[0],
                stops[^1],
                journey.DurationMinutes,
                stops,
                free.Kg,
                free.Desi,
                price,
                Currency));
        }

        return results
            .OrderBy(r => r.FromStop.DepartureAt)
            .ThenBy(r => r.Price)
            .ThenBy(r => r.TripId)
            .ToList();
    }

    private sealed record SearchCandidates(IReadOnlyList<Trip> Trips, IReadOnlyDictionary<int, Tariff> Tariffs);

    /// <summary>
    /// Coarse filter in SQL: a scheduled trip of an active company and an active bus with a from-city stop departing later on this day,
    /// followed by a to-city stop. The exact boarding/drop-off choice happens in memory. Entities are untracked and
    /// treated as read-only because they may be shared through the cache.
    /// </summary>
    private async Task<SearchCandidates> LoadCandidatesAsync(
        int fromCityId, int toCityId, DateTime dayStart, DateTime dayEnd, DateTime now, CancellationToken ct)
    {
        var trips = await db.Trips
            .AsNoTracking()
            .AsSplitQuery()
            .Where(t => t.Status == TripStatus.Scheduled && t.Company.IsActive && t.Bus.IsActive)
            .Where(t => t.Stops.Any(from =>
                from.Station.District.CityId == fromCityId
                && from.DepartureAt >= dayStart
                && from.DepartureAt < dayEnd
                && from.DepartureAt > now
                && t.Stops.Any(to => to.Station.District.CityId == toCityId && to.Sequence > from.Sequence)))
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .Include(t => t.Company)
            .ToListAsync(ct);

        if (trips.Count == 0)
        {
            return new SearchCandidates([], new Dictionary<int, Tariff>());
        }

        var companyIds = trips.Select(t => t.CompanyId).Distinct().ToList();
        var tariffs = (await db.Tariffs
                .AsNoTracking()
                .Where(t => companyIds.Contains(t.CompanyId) && t.IsActive && t.ValidFrom <= now)
                .ToListAsync(ct))
            .GroupBy(t => t.CompanyId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.ValidFrom).ThenByDescending(t => t.Id).First());

        return new SearchCandidates(trips, tariffs);
    }

    /// <summary>
    /// Boarding stop: the first stop in the from-city that the bus departs from. Drop-off: the first stop after it in the
    /// to-city. Null when the trip does not go from one to the other in that order.
    /// </summary>
    private static TripJourney? FindJourney(Trip trip, int fromCityId, int toCityId)
    {
        var ordered = trip.Stops.OrderBy(s => s.Sequence).ToList();
        var from = ordered.FirstOrDefault(s => s.Station.District.CityId == fromCityId && s.DepartureAt is not null);
        if (from is null)
        {
            return null;
        }

        var to = ordered.FirstOrDefault(s => s.Sequence > from.Sequence && s.Station.District.CityId == toCityId);
        return to is null ? null : TripJourney.Create(trip, from, to);
    }
}
