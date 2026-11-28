namespace ObiKargo.Api.Infrastructure.Email;

/// <summary>
/// Settings for the Cloudflare Worker e-mail relay (config section "CloudflareEmail").
/// An empty <see cref="Endpoint"/> means the relay is not configured and the sender is not registered.
/// </summary>
public sealed class CloudflareEmailOptions
{
    public const string SectionName = "CloudflareEmail";

    /// <summary>Full URL of the worker send endpoint (ends with /send). Empty when the relay is disabled.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Value of the x-api-key header the worker validates.</summary>
    public string Secret { get; set; } = string.Empty;
}
