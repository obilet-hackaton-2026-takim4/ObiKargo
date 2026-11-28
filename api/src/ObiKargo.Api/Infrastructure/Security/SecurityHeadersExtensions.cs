namespace ObiKargo.Api.Infrastructure.Security;

/// <summary>Baseline browser headers on every API response. The two UIs add theirs in their nginx configs.</summary>
public static class SecurityHeadersExtensions
{
    public static IApplicationBuilder UseBaselineSecurityHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        await next();
    });
}
