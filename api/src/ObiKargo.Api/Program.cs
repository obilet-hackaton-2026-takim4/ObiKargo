using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Sentry;
using Sentry.AspNetCore;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Features;
using ObiKargo.Api.Features.Mcp;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Simulation;
using ObiKargo.Api.Features.Support;
using ObiKargo.Api.Infrastructure.Auth;
using ObiKargo.Api.Infrastructure.Email;
using ObiKargo.Api.Infrastructure.Errors;
using ObiKargo.Api.Infrastructure.Llm;
using ObiKargo.Api.Infrastructure.RateLimiting;
using ObiKargo.Api.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---- Observability (workstream C, C8) ----------------------------------------------------------------------------------
// Sentry is fully off while Sentry:Dsn is empty; filling it (server .env: SENTRY_DSN) turns on errors, traces and
// metrics. No personal data (e-mail, phone, card) is ever attached.
builder.WebHost.UseSentry(options =>
{
    // No personal data (e-mail, phone, card) is ever attached; request bodies are not read by default.
    options.SendDefaultPii = false;
});

// ---- Options -------------------------------------------------------------------------------------------------------
builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.SectionName));
builder.Services.Configure<CapacityOptions>(config.GetSection(CapacityOptions.SectionName));
builder.Services.Configure<SeedOptions>(config.GetSection(SeedOptions.SectionName));
builder.Services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.SectionName));
builder.Services.Configure<LlmOptions>(config.GetSection(LlmOptions.SectionName));
builder.Services.Configure<CloudflareEmailOptions>(config.GetSection(CloudflareEmailOptions.SectionName));

var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey is missing or shorter than 32 bytes. Set the JWT_SIGNING_KEY secret (env var Jwt__SigningKey).");
}

// ---- Data ----------------------------------------------------------------------------------------------------------
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(config.GetConnectionString("Default"), sql => sql.EnableRetryOnFailure()));
builder.Services.AddScoped<DbSeeder>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);

// ---- Auth ----------------------------------------------------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddSingleton<IPasswordHasher<AdminUser>, PasswordHasher<AdminUser>>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep claim names exactly as issued ("sub", "perm", ...) instead of the legacy XML-schema names.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
        // A deactivated user must lose access at once, not when the token expires.
        options.Events = new JwtBearerEvents { OnTokenValidated = ActiveUserTokenValidator.RejectInactiveAsync };
    });
builder.Services.AddAuthorization(options => options.AddObiKargoPolicies());

// ---- Customer funnel (workstream A) -----------------------------------------------------------------------------------
builder.Services.AddCoreFeatures();

// ---- MCP for external AI assistants (workstream C, C14) -----------------------------------------------------------------
// Read-only tools over Streamable HTTP at /api/public/mcp, anonymous and under the general rate limit.
builder.Services.AddObiKargoMcp();

// ---- Infrastructure owned by workstream C (replace the placeholders there) --------------------------------------------
// Prefer explicitly configured SMTP; otherwise use the Cloudflare Worker relay when both settings are present.
// The log-only sender remains the safe development default.
var smtp = config.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>() ?? new SmtpOptions();
var cloudflareEmail = config.GetSection(CloudflareEmailOptions.SectionName).Get<CloudflareEmailOptions>()
    ?? new CloudflareEmailOptions();
if (!string.IsNullOrWhiteSpace(smtp.Host))
{
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
}
else if (!string.IsNullOrWhiteSpace(cloudflareEmail.Endpoint) && !string.IsNullOrWhiteSpace(cloudflareEmail.Secret))
{
    builder.Services.AddHttpClient<CloudflareEmailSender>(http => http.Timeout = TimeSpan.FromSeconds(10));
    builder.Services.AddTransient<IEmailSender>(services => services.GetRequiredService<CloudflareEmailSender>());
}
else
{
    builder.Services.AddSingleton<IEmailSender, LogEmailSender>();
}

// ---- Live support (workstream C, C6) -----------------------------------------------------------------------------------
builder.Services.AddHttpClient<ILlmClient, ZaiLlmClient>((sp, http) =>
{
    var llm = sp.GetRequiredService<IOptions<LlmOptions>>().Value;
    http.BaseAddress = new Uri(llm.BaseUrl.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(Math.Max(5, llm.TimeoutSeconds));
    if (!string.IsNullOrWhiteSpace(llm.ApiKey))
    {
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", llm.ApiKey);
    }
});
builder.Services.AddScoped<ISupportChatService, SupportChatService>();
builder.Services.AddScoped<SupportTicketService>();
builder.Services.AddSingleton<SupportChatRateLimiter>();

// ---- Background work -------------------------------------------------------------------------------------------------
builder.Services.AddHostedService<SimulationService>();
builder.Services.AddHostedService<OrderAutoCancelService>();

// ---- HTTP ------------------------------------------------------------------------------------------------------------
// Behind the live proxy (Cloudflare Tunnel, the UIs' nginx) the public scheme and host arrive in X-Forwarded-* headers.
// The container is not reachable directly, so every caller is treated as a trusted proxy.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services
    .AddControllers()
    // Every text the API returns is Turkish and showable; DataAnnotations default to English.
    .AddMvcOptions(options =>
    {
        options.ModelMetadataDetailsProviders.Add(new TurkishValidationMessages());
        // "{0}" in those messages is the field's Turkish name, not "FullName".
        options.ModelMetadataDetailsProviders.Add(new TurkishDisplayNames());
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // Numbers are numbers: a quoted "12" is a 400, and the contract says number instead of number-or-string.
        o.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    });
// The OpenAPI generator reads these (minimal API) options, so they must match the controller options above.
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = TurkishProblemDetails.Customize);
builder.Services.AddBaselineRateLimiting(config);

var corsOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

const string bearerScheme = "Bearer";
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "ObiKargo API";
        document.Info.Description =
            "Sözleşme tek doğruluk kaynağıdır. İstemci tipleri bu belgeden üretilir (web ve admin: npm run gen:api).";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[bearerScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "POST /api/admin/auth/login yanıtındaki accessToken",
        };
        return Task.CompletedTask;
    });

    // Mark every endpoint that requires a signed-in user, so Swagger UI sends the token and the docs show the lock.
    options.AddOperationTransformer((operation, context, _) =>
    {
        // Query models are C# classes (PascalCase); binding is case-insensitive, so publish the camelCase the clients use.
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            if (parameter.In == ParameterLocation.Query && parameter.Name is { Length: > 0 } name)
            {
                parameter.Name = char.ToLowerInvariant(name[0]) + name[1..];
            }
        }

        // Stable ids ("Search_Search", "Shipments_Measure") so generated clients get named operations.
        var route = context.Description.ActionDescriptor.RouteValues;
        if (route.TryGetValue("controller", out var controller) && route.TryGetValue("action", out var action))
        {
            operation.OperationId = $"{controller}_{action}";
        }

        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(bearerScheme, context.Document)] = [],
            });
        }
        return Task.CompletedTask;
    });
});

var app = builder.Build();

// First, so everything after it sees the public scheme and host.
app.UseForwardedHeaders();
app.UseBaselineSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseBaselineRateLimiting();

// Swagger UI and the OpenAPI document are a development aid, not part of the live site (C13): Production hides
// both. scripts/export-openapi.sh boots Production without a database and reads /openapi/v1.json to regenerate
// the contract, so it opts back in with OpenApi__Enabled=true.
if (!app.Environment.IsProduction() || config.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "ObiKargo API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapObiKargoMcp();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).ExcludeFromDescription();

await app.InitializeDatabaseAsync();
await app.RunAsync();

/// <summary>Exposed so integration tests can reference the entry assembly.</summary>
public partial class Program;
