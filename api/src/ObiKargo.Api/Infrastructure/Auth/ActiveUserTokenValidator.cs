using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;

namespace ObiKargo.Api.Infrastructure.Auth;

/// <summary>
/// Runs after the token's signature and lifetime have been checked. Authorization works from the claims inside the
/// token, which live for as long as the token does, so this is where a user who has been deactivated or removed since
/// the token was issued is stopped.
/// </summary>
public static class ActiveUserTokenValidator
{
    public static async Task RejectInactiveAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var userIdText = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (userIdText is null || !int.TryParse(userIdText, NumberStyles.None, CultureInfo.InvariantCulture, out var userId))
        {
            context.Fail("The token carries no user id.");
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var isActive = await db.AdminUsers
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => (bool?)u.IsActive)
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

        if (isActive != true)
        {
            context.Fail("The user no longer exists or is not active.");
            return;
        }

        // Permissions travel inside the token. A user whose roles changed since it was issued signs in again,
        // instead of keeping the old permissions until the token expires.
        var granted = principal!.FindAll(AuthClaims.Permission).Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        var current = (await db.AdminUserRoles
            .AsNoTracking()
            .Where(link => link.AdminUserId == userId)
            .SelectMany(link => link.Role.Permissions)
            .Select(link => link.Permission.Key)
            .Distinct()
            .ToListAsync(context.HttpContext.RequestAborted)).ToHashSet(StringComparer.Ordinal);

        if (!granted.SetEquals(current))
        {
            context.Fail("The user's permissions have changed since the token was issued.");
        }
    }
}
