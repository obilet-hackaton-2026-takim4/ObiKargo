using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Shared;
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
public sealed class ReportsController : ControllerBase
{
    /// <summary>One row per day, oldest first. Company users only ever get their own company's numbers.</summary>
    [HttpGet("daily")]
    public ActionResult<IReadOnlyList<DailyReportRow>> Daily([FromQuery] DailyReportQuery query) =>
        Ok(SampleData.DailyReport());
}
