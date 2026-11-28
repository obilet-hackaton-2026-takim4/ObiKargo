using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace ObiKargo.Api.Infrastructure.RateLimiting;

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    public bool Enabled { get; set; } = true;

    /// <summary>Requests per minute and client across the whole API.</summary>
    public int GeneralPerMinute { get; set; } = 300;

    /// <summary>Login attempts per minute and client, whether or not they succeed.</summary>
    public int LoginPerMinute { get; set; } = 10;

    /// <summary>Requests per minute and client on the public support endpoints, which anyone can call.</summary>
    public int SupportPerMinute { get; set; } = 30;
}

/// <summary>
/// One budget per client IP for the whole API, and tighter ones for the two public entry points that anyone can
/// call. The limits are global, not attributes on actions, so no controller has to know about them.
/// </summary>
public static class RateLimitingExtensions
{
    public static IServiceCollection AddBaselineRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(RateLimitOptions.SectionName).Get<RateLimitOptions>() ?? new RateLimitOptions();
        if (!options.Enabled)
        {
            return services;
        }

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = RejectAsync;
            // Every request counts towards the general budget; the two public entry points have tighter ones on top.
            limiter.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PerClient(options.GeneralPerMinute, _ => true),
                PerClient(options.LoginPerMinute, context => context.Request.Path.StartsWithSegments("/api/admin/auth/login")),
                PerClient(options.SupportPerMinute, context => context.Request.Path.StartsWithSegments("/api/public/support")));
        });
        // Tells UseBaselineRateLimiting that the middleware may be added. IOptions<T> cannot answer that: it hands
        // out an instance for every T, registered or not.
        services.AddSingleton(new BaselineRateLimiting());

        return services;
    }

    /// <summary>Applies the limiter when it was registered; a no-op when rate limiting is switched off.</summary>
    public static IApplicationBuilder UseBaselineRateLimiting(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateScope();
        return scope.ServiceProvider.GetService<BaselineRateLimiting>() is null ? app : app.UseRateLimiter();
    }

    private sealed class BaselineRateLimiting;

    // A partitioned limiter keeps one limiter per partition key. Requests that a tighter budget does not apply to
    // must therefore not reuse the client's key there, or they would be counted by the limiter already built for
    // that client; they get a fixed key of their own instead.
    private const string NotLimited = "not-limited";

    private static PartitionedRateLimiter<HttpContext> PerClient(int perMinute, Func<HttpContext, bool> appliesTo) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            appliesTo(context)
                ? RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = perMinute,
                    Window = TimeSpan.FromMinutes(1),
                })
                : RateLimitPartition.GetNoLimiter(NotLimited));

    private static string ClientKey(HttpContext context)
    {
        // Cloudflare sets this to the visitor's address and overwrites whatever the client sent. Without it (internal
        // callers, tests) the network peer is used. The API itself is not reachable directly, so the header can be trusted.
        if (IPAddress.TryParse(context.Request.Headers["CF-Connecting-IP"].ToString(), out var address))
        {
            return address.ToString();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static async ValueTask RejectAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        await Results.Problem(
            statusCode: StatusCodes.Status429TooManyRequests,
            title: "Çok fazla istek",
            detail: "Kısa bir süre sonra tekrar deneyin.").ExecuteAsync(context.HttpContext);
    }
}
