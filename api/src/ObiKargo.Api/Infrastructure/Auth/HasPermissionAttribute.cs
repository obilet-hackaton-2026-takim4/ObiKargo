using Microsoft.AspNetCore.Authorization;
using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Infrastructure.Auth;

/// <summary>Requires the caller's token to carry the given permission key (see <see cref="Permissions"/>).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "perm:";

    public HasPermissionAttribute(string permission)
    {
        Policy = PolicyPrefix + permission;
    }
}

/// <summary>Restricts an endpoint to site administrators (users without a company).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SiteAdminOnlyAttribute : AuthorizeAttribute
{
    public const string PolicyName = "site-admin";

    public SiteAdminOnlyAttribute()
    {
        Policy = PolicyName;
    }
}

public static class AuthorizationSetup
{
    public static void AddObiKargoPolicies(this AuthorizationOptions options)
    {
        foreach (var permission in Permissions.All.Keys)
        {
            options.AddPolicy(
                HasPermissionAttribute.PolicyPrefix + permission,
                policy => policy.RequireAuthenticatedUser().RequireClaim(AuthClaims.Permission, permission));
        }

        options.AddPolicy(
            SiteAdminOnlyAttribute.PolicyName,
            policy => policy.RequireAuthenticatedUser().RequireClaim(AuthClaims.SiteAdmin, "true"));
    }
}
