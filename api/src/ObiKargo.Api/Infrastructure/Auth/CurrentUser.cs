using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ObiKargo.Api.Infrastructure.Auth;

/// <summary>The authenticated back-office user of the current request.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    int UserId { get; }
    /// <summary>Null for site administrators.</summary>
    int? CompanyId { get; }
    bool IsSiteAdmin { get; }
    bool HasPermission(string permission);

    /// <summary>
    /// Resolves which company a query may read. Company users always get their own company, whatever they asked for;
    /// site administrators get what they asked for (null = all companies).
    /// Every admin query that touches company-owned data MUST go through this.
    /// </summary>
    int? ScopeCompanyId(int? requestedCompanyId);
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int UserId =>
        int.TryParse(Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new InvalidOperationException("No authenticated user on this request.");

    public int? CompanyId =>
        int.TryParse(Principal?.FindFirstValue(AuthClaims.CompanyId), out var id) ? id : null;

    public bool IsSiteAdmin => Principal?.FindFirstValue(AuthClaims.SiteAdmin) == "true";

    public bool HasPermission(string permission) =>
        Principal?.HasClaim(AuthClaims.Permission, permission) == true;

    public int? ScopeCompanyId(int? requestedCompanyId) => IsSiteAdmin ? requestedCompanyId : CompanyId
        ?? throw new InvalidOperationException("Company user without a company claim.");
}
