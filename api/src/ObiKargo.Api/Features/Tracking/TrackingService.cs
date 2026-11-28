using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Insurance;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Features.Tracking;

/// <inheritdoc />
public sealed class TrackingService(AppDbContext db) : ITrackingService
{
    public async Task<TrackingResult?> FindAsync(string trackingNumber, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(trackingNumber))
        {
            return null;
        }

        // Tracking numbers are stored upper case, so an exact match keeps the unique index usable.
        var normalized = trackingNumber.Trim().ToUpperInvariant();

        var order = await db.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Company)
            .Include(o => o.FromStop).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(o => o.ToStop).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Include(o => o.Cargo)
            .Include(o => o.Events).ThenInclude(e => e.Station!).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .SingleOrDefaultAsync(o => o.TrackingNumber == normalized, ct);

        return order is null ? null : Map(order);
    }

    private static TrackingResult Map(Order order)
    {
        var dropOffStationId = order.ToStop.StationId;

        var events = order.Events
            .OrderBy(e => e.OccurredAt)
            .ThenBy(e => e.Id)
            .Select(e => new TrackingEvent(
                e.Type.ToString(),
                TrackingTexts.EventTitle(e.Type, e.StationId is null ? null : e.StationId == dropOffStationId),
                e.Note,
                e.OccurredAt,
                e.Station?.District.City.Name,
                e.Station?.District.Name,
                e.Station?.Name))
            .ToList();

        var cargo = order.Cargo;

        return new TrackingResult(
            order.TrackingNumber,
            order.Status.ToString(),
            TrackingTexts.Status(order.Status),
            order.Company.Name,
            order.FromStop.ToStopInfo(),
            order.ToStop.ToStopInfo(),
            // The drop-off stop is never the first stop of a trip, so it always has an arrival time.
            order.ToStop.ArrivalAt ?? order.ToStop.DepartureAt ?? default,
            new TrackedCargo(cargo.DeclaredKg, cargo.DeclaredDesi, cargo.ActualKg, cargo.ActualDesi, cargo.PriceDifference),
            events,
            OrderExtras.Insurances(order.ExtrasJson));
    }
}
