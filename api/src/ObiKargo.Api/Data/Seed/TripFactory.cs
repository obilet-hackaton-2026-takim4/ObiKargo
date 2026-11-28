using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;

namespace ObiKargo.Api.Data.Seed;

/// <summary>Builds a dummy trip (stops + one segment per leg) from a route template. Shared by the seeder and the simulation job.</summary>
public static class TripFactory
{
    public static Trip Create(
        int companyId,
        Bus bus,
        SeedCatalog.RouteSeed route,
        bool reversed,
        DateTime departureUtc,
        IReadOnlyDictionary<string, int> stationIdsByKey,
        CapacityOptions capacity,
        Random random,
        DateTime nowUtc)
    {
        var template = reversed ? Reverse(route.Stops) : route.Stops;
        var model = bus.BusModel;

        var trip = new Trip
        {
            CompanyId = companyId,
            BusId = bus.Id,
            DepartureAt = departureUtc,
            Status = TripStatus.Scheduled,
            IsSimulated = true,
            CreatedAt = nowUtc,
        };

        for (var i = 0; i < template.Count; i++)
        {
            var isFirst = i == 0;
            var isLast = i == template.Count - 1;
            // Each intermediate stop before this one adds its waiting time.
            DateTime? arrival = isFirst
                ? null
                : departureUtc.AddMinutes(template[i].Minutes + SeedCatalog.DwellMinutes * (i - 1));
            DateTime? departure = isFirst
                ? departureUtc
                : isLast ? null : arrival!.Value.AddMinutes(SeedCatalog.DwellMinutes);

            trip.Stops.Add(new TripStop
            {
                Sequence = i,
                StationId = stationIdsByKey[template[i].StationKey],
                ArrivalAt = arrival,
                DepartureAt = departure,
                DistanceFromStartKm = template[i].Km,
            });
        }

        trip.ArrivalAt = trip.Stops[^1].ArrivalAt!.Value;

        // One occupancy level per trip with a little variation per leg, so numbers look plausible rather than random noise.
        var baseOccupancy = 0.25 + random.NextDouble() * 0.55;
        for (var i = 0; i < trip.Stops.Count - 1; i++)
        {
            var occupancy = Math.Clamp(baseOccupancy + (random.NextDouble() - 0.5) * 0.2, 0.05, 0.98);
            var soldSeats = (int)Math.Round(model.SeatCount * occupancy);

            var free = CapacityCalculator.FreeOnSegment(
                model.LuggageCapacityKg, model.LuggageCapacityDesi, new SegmentLoad(soldSeats, 0m, 0m), capacity);
            var cargoKg = Math.Min(free.Kg, random.Next(0, 13) * 10m);
            var cargoDesi = Math.Min(free.Desi, random.Next(0, 21) * 10m);

            trip.Segments.Add(new TripSegment
            {
                Sequence = i,
                FromStop = trip.Stops[i],
                ToStop = trip.Stops[i + 1],
                SoldSeats = soldSeats,
                CargoKg = cargoKg,
                CargoDesi = cargoDesi,
            });
        }

        return trip;
    }

    private static List<SeedCatalog.RouteStop> Reverse(IReadOnlyList<SeedCatalog.RouteStop> stops)
    {
        var totalKm = stops[^1].Km;
        var totalMinutes = stops[^1].Minutes;
        return stops
            .Reverse()
            .Select(s => new SeedCatalog.RouteStop(s.StationKey, totalKm - s.Km, totalMinutes - s.Minutes))
            .ToList();
    }
}
