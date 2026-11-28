using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;

namespace ObiKargo.Api.Features.Search;

/// <summary>
/// One parcel's ride on a trip: from a boarding stop to a later drop-off stop, covering segments
/// <c>From.Sequence .. To.Sequence - 1</c>. Shared by search, booking, reservation adjustment and simulation so the
/// "which segments does this parcel occupy" rule lives in one place.
/// </summary>
/// <remarks>The trip must be loaded with <c>Stops</c>, <c>Segments</c> and <c>Bus.BusModel</c>.</remarks>
public sealed class TripJourney
{
    private TripJourney(Trip trip, TripStop from, TripStop to, IReadOnlyList<TripSegment> segments)
    {
        Trip = trip;
        From = from;
        To = to;
        Segments = segments;
    }

    public Trip Trip { get; }
    public TripStop From { get; }
    public TripStop To { get; }

    /// <summary>The segments the parcel occupies, in order.</summary>
    public IReadOnlyList<TripSegment> Segments { get; }

    public int DistanceKm => To.DistanceFromStartKm - From.DistanceFromStartKm;

    public int DurationMinutes => (int)Math.Round((To.ArrivalAt!.Value - From.DepartureAt!.Value).TotalMinutes);

    /// <summary>Free capacity on the tightest segment of the journey (see <see cref="CapacityCalculator.FreeOnJourney"/>).</summary>
    public FreeCapacity FreeCapacity(CapacityOptions options)
    {
        var model = Trip.Bus.BusModel;
        return CapacityCalculator.FreeOnJourney(
            model.LuggageCapacityKg,
            model.LuggageCapacityDesi,
            Segments.Select(s => new SegmentLoad(s.SoldSeats, s.CargoKg, s.CargoDesi)),
            options);
    }

    /// <summary>Null when either stop is not on the trip or the drop-off stop does not come after the boarding stop.</summary>
    public static TripJourney? Create(Trip trip, int fromStopId, int toStopId)
    {
        var from = trip.Stops.FirstOrDefault(s => s.Id == fromStopId);
        var to = trip.Stops.FirstOrDefault(s => s.Id == toStopId);
        return from is null || to is null ? null : Create(trip, from, to);
    }

    /// <summary>Null when the drop-off stop does not come after the boarding stop.</summary>
    public static TripJourney? Create(Trip trip, TripStop from, TripStop to)
    {
        if (to.Sequence <= from.Sequence)
        {
            return null;
        }

        var segments = trip.Segments
            .Where(s => s.Sequence >= from.Sequence && s.Sequence < to.Sequence)
            .OrderBy(s => s.Sequence)
            .ToList();

        // A trip with a missing segment row is corrupt; refuse rather than under-count the load.
        return segments.Count == to.Sequence - from.Sequence ? new TripJourney(trip, from, to, segments) : null;
    }
}
