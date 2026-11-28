using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Search;

public static class StopInfoMapper
{
    /// <summary>Requires <c>Station.District.City</c> to be loaded.</summary>
    public static StopInfo ToStopInfo(this TripStop stop) => new(
        stop.Id,
        stop.Sequence,
        stop.Station.Name,
        stop.Station.District.City.Name,
        stop.Station.District.Name,
        stop.ArrivalAt,
        stop.DepartureAt);
}
