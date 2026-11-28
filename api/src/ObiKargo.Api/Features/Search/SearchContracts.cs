using System.ComponentModel.DataAnnotations;

namespace ObiKargo.Api.Features.Search;

public sealed class TripSearchQuery
{
    [Required, Range(1, int.MaxValue)]
    public int FromCityId { get; set; }

    [Required, Range(1, int.MaxValue)]
    public int ToCityId { get; set; }

    /// <summary>Local (Europe/Istanbul) calendar day of departure from the boarding stop.</summary>
    [Required]
    public DateOnly Date { get; set; }

    /// <summary>Declared weight. At least one of kg / desi must be greater than zero.</summary>
    [Range(0, 1000)]
    public decimal Kg { get; set; }

    /// <summary>Declared volumetric size (width x length x height in cm / 3000).</summary>
    [Range(0, 1000)]
    public decimal Desi { get; set; }
}

public sealed record CompanyRef(int Id, string Name);

public sealed record BusRef(string Brand, string Model);

/// <param name="ArrivalAt">UTC. Null for the first stop of the trip.</param>
/// <param name="DepartureAt">UTC. Null for the last stop of the trip.</param>
public sealed record StopInfo(
    int StopId,
    int Sequence,
    string StationName,
    string CityName,
    string DistrictName,
    DateTime? ArrivalAt,
    DateTime? DepartureAt);

/// <param name="FromStop">Where the parcel boards.</param>
/// <param name="ToStop">Where the parcel is dropped off.</param>
/// <param name="Stops">Every stop between FromStop and ToStop inclusive, in order.</param>
/// <param name="AvailableKg">Free capacity on the tightest segment of this journey.</param>
/// <param name="Price">Price for the kg/desi in the query, from the company's active tariff.</param>
public sealed record TripSearchResult(
    int TripId,
    CompanyRef Company,
    BusRef Bus,
    StopInfo FromStop,
    StopInfo ToStop,
    int DurationMinutes,
    IReadOnlyList<StopInfo> Stops,
    decimal AvailableKg,
    decimal AvailableDesi,
    decimal Price,
    string Currency);
