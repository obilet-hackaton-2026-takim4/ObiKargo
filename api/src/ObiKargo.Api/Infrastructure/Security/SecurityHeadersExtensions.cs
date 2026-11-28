namespace ObiKargo.Api.Infrastructure.Security;

/// <summary>Baseline browser headers on every API response. The two UIs add theirs in their nginx configs.</summary>
public static class SecurityHeadersExtensions
{
    public static IApplicationBuilder UseBaselineSecurityHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        // The public edge is HTTPS-only, so browsers are told to keep it that way for a year, subdomains
        // included. Sent unconditionally like the rest: browsers ignore it on the plain HTTP the API speaks
        // inside the Docker network.
        context.Response.Headers.StrictTransportSecurity = "max-age=31536000; includeSubDomains";
        await next();
    });
}
