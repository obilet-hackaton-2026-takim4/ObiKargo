using ObiKargo.Api.Domain.Insurance;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Features.Tracking;

public sealed record TrackedCargo(
    decimal DeclaredKg,
    decimal DeclaredDesi,
    decimal? ActualKg,
    decimal? ActualDesi,
    decimal? PriceDifference);

/// <param name="Type">ShipmentEventType name, e.g. "ArrivedAtStop".</param>
/// <param name="Title">Short Turkish label ready to display.</param>
public sealed record TrackingEvent(
    string Type,
    string Title,
    string? Description,
    DateTime OccurredAt,
    string? CityName,
    string? DistrictName,
    string? StationName);

/// <param name="Status">OrderStatus name, e.g. "InTransit".</param>
/// <param name="StatusText">Turkish label ready to display.</param>
/// <param name="Events">Oldest first.</param>
/// <param name="Insurance">Insurance bought with the order; empty when the parcel is not insured.</param>
public sealed record TrackingResult(
    string TrackingNumber,
    string Status,
    string StatusText,
    string CompanyName,
    StopInfo From,
    StopInfo To,
    DateTime EstimatedArrivalAt,
    TrackedCargo Cargo,
    IReadOnlyList<TrackingEvent> Events,
    IReadOnlyList<OrderInsuranceLine> Insurance);
