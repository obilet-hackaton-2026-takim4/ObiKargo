namespace ObiKargo.Api.Domain.Capacity;

/// <summary>How much of the luggage hold each sold seat is assumed to use. Bound from the "Capacity" config section.</summary>
public sealed class CapacityOptions
{
    public const string SectionName = "Capacity";

    public decimal PassengerLuggageKg { get; set; } = 25m;
    public decimal PassengerLuggageDesi { get; set; } = 30m;
}

/// <summary>Occupancy of one trip segment.</summary>
public readonly record struct SegmentLoad(int SoldSeats, decimal CargoKg, decimal CargoDesi);

public readonly record struct FreeCapacity(decimal Kg, decimal Desi)
{
    public bool CanFit(decimal kg, decimal desi) => kg <= Kg && desi <= Desi;
}

/// <summary>
/// The one capacity rule of the project:
/// free(segment) = bus luggage capacity - sold seats * passenger allowance - cargo already booked.
/// A parcel fits a journey when it fits every segment between its boarding and drop-off stops,
/// so the free capacity of a journey is the minimum over those segments. Kg and desi are checked independently.
/// </summary>
public static class CapacityCalculator
{
    public static FreeCapacity FreeOnSegment(
        decimal luggageCapacityKg,
        decimal luggageCapacityDesi,
        SegmentLoad load,
        CapacityOptions options)
    {
        var kg = luggageCapacityKg - load.SoldSeats * options.PassengerLuggageKg - load.CargoKg;
        var desi = luggageCapacityDesi - load.SoldSeats * options.PassengerLuggageDesi - load.CargoDesi;
        return new FreeCapacity(Math.Max(0m, kg), Math.Max(0m, desi));
    }

    /// <param name="segments">The segments the parcel travels on (boarding stop sequence up to, not including, the drop-off stop sequence).</param>
    public static FreeCapacity FreeOnJourney(
        decimal luggageCapacityKg,
        decimal luggageCapacityDesi,
        IEnumerable<SegmentLoad> segments,
        CapacityOptions options)
    {
        decimal? minKg = null, minDesi = null;
        foreach (var segment in segments)
        {
            var free = FreeOnSegment(luggageCapacityKg, luggageCapacityDesi, segment, options);
            minKg = minKg is null ? free.Kg : Math.Min(minKg.Value, free.Kg);
            minDesi = minDesi is null ? free.Desi : Math.Min(minDesi.Value, free.Desi);
        }

        if (minKg is null || minDesi is null)
        {
            throw new ArgumentException("A journey must cover at least one segment.", nameof(segments));
        }

        return new FreeCapacity(minKg.Value, minDesi.Value);
    }
}
