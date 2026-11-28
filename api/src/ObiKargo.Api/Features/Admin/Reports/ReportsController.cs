using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Infrastructure.Auth;

namespace ObiKargo.Api.Features.Admin.Reports;

public sealed class DailyReportQuery
{
    /// <summary>Inclusive, local (Europe/Istanbul) day. Defaults to 7 days ago.</summary>
    public DateOnly? From { get; set; }
    /// <summary>Inclusive. Defaults to today.</summary>
    public DateOnly? To { get; set; }
    /// <summary>Ignored for company users.</summary>
    public int? CompanyId { get; set; }
    /// <summary>Include orders created by the simulation job. Default true so the demo has data.</summary>
    public bool IncludeSimulated { get; set; } = true;
}

/// <param name="Revenue">Sum of charges and extra charges minus refunds.</param>
public sealed record DailyReportRow(
    DateOnly Date,
    int OrderCount,
    decimal Revenue,
    decimal CargoKg,
    decimal CargoDesi,
    decimal ExtraCharges,
    decimal Refunds);

/// <summary>Daily sales and operations report. Owner: workstream C.</summary>
[ApiController]
[Route("api/admin/reports")]
[Tags("Admin - Reports")]
[HasPermission(Permissions.ReportsView)]
public sealed class ReportsController(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : ControllerBase
{
    private const int MaxDays = 92;

    /// <summary>One row per day, oldest first. Company users only ever get their own company's numbers.</summary>
    [HttpGet("daily")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<DailyReportRow>>> Daily([FromQuery] DailyReportQuery query, CancellationToken ct)
    {
        var today = IstanbulTime.LocalDate(clock.GetUtcNow().UtcDateTime);
        var to = query.To ?? today;
        var from = query.From ?? to.AddDays(-6);
        if (from > to)
        {
            ModelState.AddModelError(nameof(query.From), "Başlangıç tarihi bitiş tarihinden sonra olamaz.");
            return ValidationProblem(ModelState);
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxDays)
        {
            ModelState.AddModelError(nameof(query.From), $"Rapor en fazla {MaxDays} günü kapsayabilir.");
            return ValidationProblem(ModelState);
        }

        var companyId = currentUser.ScopeCompanyId(query.CompanyId);
        return Ok(await DailyReport.BuildAsync(db, companyId, from, to, query.IncludeSimulated, ct));
    }
}

/// <summary>The daily report numbers, shared by the report screen and the dashboard.</summary>
public static class DailyReport
{
    /// <summary>
    /// Orders are grouped by the Turkish day they were created on. Cancelled orders are left out. Weight and volume use
    /// the real measurement when there is one, else the declaration. Revenue is charges + extra charges - refunds.
    /// </summary>
    public static async Task<IReadOnlyList<DailyReportRow>> BuildAsync(
        AppDbContext db, int? companyId, DateOnly from, DateOnly to, bool includeSimulated, CancellationToken ct)
    {
        var (startUtc, _) = IstanbulTime.DayRangeUtc(from);
        var (_, endUtc) = IstanbulTime.DayRangeUtc(to);

        var orders = db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= startUtc && o.CreatedAt < endUtc && o.Status != OrderStatus.Cancelled);
        if (companyId is { } scoped)
        {
            orders = orders.Where(o => o.CompanyId == scoped);
        }

        if (!includeSimulated)
        {
            orders = orders.Where(o => !o.IsSimulated);
        }

        // Aggregated in memory: SQLite (tests) cannot sum decimals, and a 3-month window of demo orders is small.
        var rows = await orders
            .Select(o => new
            {
                o.CreatedAt,
                Kg = o.Cargo.ActualKg ?? o.Cargo.DeclaredKg,
                Desi = o.Cargo.ActualDesi ?? o.Cargo.DeclaredDesi,
                Payments = o.Payments
                    .Where(p => p.Status == PaymentStatus.Succeeded)
                    .Select(p => new { p.Type, p.Amount })
                    .ToList(),
            })
            .ToListAsync(ct);

        var byDay = rows.GroupBy(r => IstanbulTime.LocalDate(r.CreatedAt)).ToDictionary(g => g.Key);
        var result = new List<DailyReportRow>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (!byDay.TryGetValue(day, out var group))
            {
                result.Add(new DailyReportRow(day, 0, 0m, 0m, 0m, 0m, 0m));
                continue;
            }

            var payments = group.SelectMany(r => r.Payments).ToList();
            var charges = payments.Where(p => p.Type == PaymentType.Charge).Sum(p => p.Amount);
            var extra = payments.Where(p => p.Type == PaymentType.ExtraCharge).Sum(p => p.Amount);
            var refunds = payments.Where(p => p.Type == PaymentType.Refund).Sum(p => p.Amount);
            result.Add(new DailyReportRow(
                day,
                group.Count(),
                charges + extra - refunds,
                group.Sum(r => r.Kg),
                group.Sum(r => r.Desi),
                extra,
                refunds));
        }

        return result;
    }
}
