using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Features.Admin;

/// <summary>Helpers shared by the admin controllers. Owner: workstream C.</summary>
public static class AdminHelpers
{
    /// <summary>
    /// Drops every cached search that may list one of the company's upcoming trips. Search results carry the company's
    /// tariff and depend on the company being active, so tariff and company changes call this.
    /// </summary>
    public static async Task InvalidateCompanyTripsAsync(
        AppDbContext db, ISearchCache cache, int companyId, DateTime nowUtc, CancellationToken ct)
    {
        var tripIds = await db.Trips
            .Where(t => t.CompanyId == companyId && t.Status == TripStatus.Scheduled && t.DepartureAt > nowUtc)
            .Select(t => t.Id)
            .ToListAsync(ct);
        foreach (var tripId in tripIds)
        {
            cache.InvalidateTrip(tripId);
        }
    }

    public static ObjectResult NotFoundProblem(this ControllerBase controller, string title, string detail) =>
        (ObjectResult)controller.Problem(statusCode: StatusCodes.Status404NotFound, title: title, detail: detail);

    public static ObjectResult ConflictProblem(this ControllerBase controller, string title, string detail) =>
        (ObjectResult)controller.Problem(statusCode: StatusCodes.Status409Conflict, title: title, detail: detail);

    /// <summary>
    /// Company a write belongs to. Company users always write to their own company; a site administrator must name one.
    /// Returns null (and adds a model error) when a site administrator did not.
    /// </summary>
    public static int? ResolveWriteCompanyId(
        this ControllerBase controller, Infrastructure.Auth.ICurrentUser currentUser, int? requestedCompanyId)
    {
        var companyId = currentUser.ScopeCompanyId(requestedCompanyId);
        if (companyId is null)
        {
            controller.ModelState.AddModelError("companyId", "Firma seçmelisiniz.");
        }

        return companyId;
    }
}
