using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Reports;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Dashboard;

/// <param name="AwaitingDropOff">Paid orders whose parcel has not been brought to the station yet.</param>
public sealed record ShipmentCounts(
    int AwaitingDropOff,
    int Accepted,
    int InTransit,
    int ReadyForPickup,
    int DeliveredToday);

/// <param name="TodayDepartures">Trips leaving today (Turkey day), cancelled ones excluded.</param>
/// <param name="OnTheRoad">Trips that have departed and not arrived yet.</param>
public sealed record TripCounts(int TodayDepartures, int OnTheRoad, int UpcomingScheduled);

/// <summary>
/// Home screen numbers. Each section is null when the user lacks the permission behind it, so the screen shows only
/// what the user can open.
/// </summary>
/// <param name="Last7Days">Daily report rows for the last seven days, oldest first (reports.view).</param>
/// <param name="OpenTickets">Open and in-progress support tickets the user can see (tickets.view).</param>
public sealed record DashboardSummary(
    DateOnly Today,
    ShipmentCounts? Shipments,
    TripCounts? Trips,
    IReadOnlyList<DailyReportRow>? Last7Days,
    int? OpenTickets);

/// <summary>Panel home screen. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin/dashboard")]
[Tags("Admin - Dashboard")]
[Authorize]
public sealed class DashboardController(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardSummary>> Get([FromQuery] int? companyId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = IstanbulTime.LocalDate(now);
        var (todayStart, todayEnd) = IstanbulTime.DayRangeUtc(today);
        var scoped = currentUser.ScopeCompanyId(companyId);

        ShipmentCounts? shipments = null;
        if (currentUser.HasPermission(Permissions.ShipmentsView))
        {
            var orders = db.Orders.AsNoTracking();
            if (scoped is { } id)
            {
                orders = orders.Where(o => o.CompanyId == id);
            }

            var byStatus = await orders
                .Where(o => o.Status == OrderStatus.Paid || o.Status == OrderStatus.Accepted
                    || o.Status == OrderStatus.InTransit || o.Status == OrderStatus.ReadyForPickup)
                .GroupBy(o => o.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            var deliveredToday = await orders.CountAsync(o => o.Status == OrderStatus.Delivered
                && o.Events.Any(e => e.Type == ShipmentEventType.Delivered && e.OccurredAt >= todayStart && e.OccurredAt < todayEnd), ct);
            int Count(OrderStatus status) => byStatus.FirstOrDefault(s => s.Status == status)?.Count ?? 0;
            shipments = new ShipmentCounts(
                Count(OrderStatus.Paid), Count(OrderStatus.Accepted), Count(OrderStatus.InTransit), Count(OrderStatus.ReadyForPickup),
                deliveredToday);
        }

        TripCounts? trips = null;
        if (currentUser.HasPermission(Permissions.TripsView))
        {
            var all = db.Trips.AsNoTracking();
            if (scoped is { } id)
            {
                all = all.Where(t => t.CompanyId == id);
            }

            trips = new TripCounts(
                await all.CountAsync(t => t.DepartureAt >= todayStart && t.DepartureAt < todayEnd && t.Status != TripStatus.Cancelled, ct),
                await all.CountAsync(t => t.Status == TripStatus.Departed, ct),
                await all.CountAsync(t => t.Status == TripStatus.Scheduled && t.DepartureAt > now, ct));
        }

        IReadOnlyList<DailyReportRow>? last7Days = null;
        if (currentUser.HasPermission(Permissions.ReportsView))
        {
            last7Days = await DailyReport.BuildAsync(db, scoped, today.AddDays(-6), today, includeSimulated: true, ct);
        }

        int? openTickets = null;
        if (currentUser.HasPermission(Permissions.TicketsView))
        {
            var tickets = db.SupportTickets.AsNoTracking().Where(t => t.Status != TicketStatus.Resolved);
            // Same visibility rule as the ticket list: company users see their own company's tickets only.
            if (!currentUser.IsSiteAdmin)
            {
                tickets = tickets.Where(t => t.CompanyId == currentUser.CompanyId);
            }
            else if (companyId is { } id)
            {
                tickets = tickets.Where(t => t.CompanyId == id);
            }

            openTickets = await tickets.CountAsync(ct);
        }

        return Ok(new DashboardSummary(today, shipments, trips, last7Days, openTickets));
    }
}
