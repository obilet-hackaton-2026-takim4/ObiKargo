namespace ObiKargo.Api.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "obikargo";
    public string Audience { get; set; } = "obikargo-admin";
    /// <summary>HMAC-SHA256 key, at least 32 characters. Comes from configuration/secrets, never from source.</summary>
    public string SigningKey { get; set; } = string.Empty;
    public int ExpiresMinutes { get; set; } = 480;
}

public static class AuthClaims
{
    public const string Permission = "perm";
    public const string CompanyId = "company_id";
    public const string SiteAdmin = "site_admin";
}
