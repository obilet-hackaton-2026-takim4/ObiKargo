namespace ObiKargo.Api.Domain;

public class Trip
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int BusId { get; set; }
    /// <summary>Departure from the first stop (UTC).</summary>
    public DateTime DepartureAt { get; set; }
    /// <summary>Arrival at the last stop (UTC).</summary>
    public DateTime ArrivalAt { get; set; }
    public TripStatus Status { get; set; }
    /// <summary>True when created by the simulation job or the seeder rather than a company user.</summary>
    public bool IsSimulated { get; set; }
    public DateTime CreatedAt { get; set; }

    public Company Company { get; set; } = null!;
    public Bus Bus { get; set; } = null!;
    public List<TripStop> Stops { get; set; } = [];
    public List<TripSegment> Segments { get; set; } = [];
}

public class TripStop
{
    public int Id { get; set; }
    public int TripId { get; set; }
    /// <summary>0-based order of the stop within the trip.</summary>
    public int Sequence { get; set; }
    public int StationId { get; set; }
    /// <summary>Null for the first stop (UTC).</summary>
    public DateTime? ArrivalAt { get; set; }
    /// <summary>Null for the last stop (UTC).</summary>
    public DateTime? DepartureAt { get; set; }
    public int DistanceFromStartKm { get; set; }

    public Trip Trip { get; set; } = null!;
    public Station Station { get; set; } = null!;
}

/// <summary>
/// The leg between two consecutive stops. Capacity is tracked per segment: a parcel travelling from
/// stop i to stop j occupies segments i .. j-1 only. See <see cref="Capacity.CapacityCalculator"/>.
/// </summary>
public class TripSegment
{
    public int Id { get; set; }
    public int TripId { get; set; }
    /// <summary>Equals the Sequence of the stop this segment starts from.</summary>
    public int Sequence { get; set; }
    public int FromStopId { get; set; }
    public int ToStopId { get; set; }
    /// <summary>Seats occupied on this segment. We do not sell tickets; the simulation job moves this number.</summary>
    public int SoldSeats { get; set; }
    public decimal CargoKg { get; set; }
    public decimal CargoDesi { get; set; }
    /// <summary>Optimistic concurrency token: the booking flow and the simulation job both write here.</summary>
    public byte[] RowVersion { get; set; } = [];

    public Trip Trip { get; set; } = null!;
    public TripStop FromStop { get; set; } = null!;
    public TripStop ToStop { get; set; } = null!;
}
