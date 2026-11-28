using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Domain.Pricing;

namespace ObiKargo.Api.Features.Search;

/// <inheritdoc />
public sealed class TripSearchService(AppDbContext db, IOptions<CapacityOptions> capacityOptions, TimeProvider clock)
    : ITripSearchService
{
    private const string Currency = "TRY";

    public async Task<IReadOnlyList<TripSearchResult>> SearchAsync(TripSearchQuery query, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var (dayStart, dayEnd) = IstanbulTime.DayRangeUtc(query.Date);
        var fromCityId = query.FromCityId;
        var toCityId = query.ToCityId;

        // TODO(A7): cache everything up to (and including) the tariff lookup for ~30 s, keyed by (from, to, day), and
        // evict the entry when an order is written. Capacity filtering and pricing below must stay after the cache so
        // different kg/desi values share the same entry.

        // Coarse filter in SQL: a scheduled trip of an active company with a from-city stop departing later on this day,
        // followed by a to-city stop. The exact boarding/drop-off choice happens in memory.
        var trips = await db.Trips
            .AsNoTracking()
            .AsSplitQuery()
            .Where(t => t.Status == TripStatus.Scheduled && t.Company.IsActive)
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
            return [];
        }

        var companyIds = trips.Select(t => t.CompanyId).Distinct().ToList();
        var tariffs = (await db.Tariffs
                .AsNoTracking()
                .Where(t => companyIds.Contains(t.CompanyId) && t.IsActive && t.ValidFrom <= now)
                .ToListAsync(ct))
            .GroupBy(t => t.CompanyId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.ValidFrom).ThenByDescending(t => t.Id).First());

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
