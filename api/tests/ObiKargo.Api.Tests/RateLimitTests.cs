using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The public endpoints can be reached by anyone, so they are capped per client. Limits are counted per client IP:
/// the live proxy reports it in CF-Connecting-IP, and without that header the network peer is used, which in tests is
/// the same unknown peer for everyone. A fresh host per test keeps the one-minute windows from leaking between tests.
/// </summary>
public class RateLimitTests : IAsyncLifetime
{
    private ApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory
        {
            ExtraWebHostSetup = builder =>
            {
                builder.UseSetting("RateLimit:Enabled", "true");
                builder.UseSetting("RateLimit:LoginPerMinute", "3");
                builder.UseSetting("RateLimit:SupportPerMinute", "2");
                builder.UseSetting("RateLimit:GeneralPerMinute", "50");
            },
        };
        await _factory.InitializeAsync();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Login_is_capped_per_client_and_says_how_long_to_wait()
    {
        var client = _factory.CreateClient();
        for (var attempt = 1; attempt <= 3; attempt++)        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await WrongPasswordAsync("203.0.113.1")).StatusCode);
        }

        var fourth = await WrongPasswordAsync("203.0.113.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, fourth.StatusCode);
        Assert.Equal("application/problem+json", fourth.Content.Headers.ContentType?.MediaType);
        using var body = await JsonDocument.ParseAsync(await fourth.Content.ReadAsStreamAsync());
        Assert.Equal("Çok fazla istek", body.RootElement.GetProperty("title").GetString());
        var retryAfter = fourth.Headers.RetryAfter?.Delta;
        Assert.True(retryAfter is { TotalSeconds: > 0 and <= 60 }, $"Retry-After must tell the client how long to wait, got {retryAfter}");
    }

    [Fact]
    public async Task Support_endpoints_are_capped_per_client()
    {
        var client = WithClientIp(_factory.CreateClient(), "203.0.113.2");
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            // The request itself is invalid; the point is that every attempt counts, whatever it would have returned.
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/public/support/tickets", new { })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/public/support/tickets", new { })).StatusCode);
    }

    [Fact]
    public async Task Each_client_has_its_own_budget()
    {
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await WrongPasswordAsync("203.0.113.3");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await WrongPasswordAsync("203.0.113.3")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WrongPasswordAsync("203.0.113.4")).StatusCode);
    }

    [Fact]
    public async Task Everything_else_falls_under_the_general_cap()
    {
        var client = _factory.CreateClient();
        for (var attempt = 1; attempt <= 50; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/public/cities")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/public/cities")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/public/stations")).StatusCode);
    }

    [Fact]
    public async Task Hitting_the_login_cap_leaves_other_endpoints_usable()
    {
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await WrongPasswordAsync("203.0.113.5");
        }

        // A partitioned limiter caches one limiter per key, so "no limit" must not be expressed with the client's
        // own key: the request would then be counted by the cached login limiter.
        Assert.Equal(HttpStatusCode.OK, (await WithClientIp(_factory.CreateClient(), "203.0.113.5").GetAsync("/api/public/cities")).StatusCode);
    }

    [Fact]
    public async Task Ordinary_requests_do_not_eat_into_the_login_budget()
    {
        var client = WithClientIp(_factory.CreateClient(), "203.0.113.6");
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/public/cities")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await WrongPasswordAsync("203.0.113.6")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WrongPasswordAsync("203.0.113.6")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WrongPasswordAsync("203.0.113.6")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await WrongPasswordAsync("203.0.113.6")).StatusCode);
    }

    private static HttpClient WithClientIp(HttpClient client, string ip)
    {
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", ip);
        return client;
    }

    /// <summary>One login attempt that fails on the password, sent as the given client.</summary>
    private Task<HttpResponseMessage> WrongPasswordAsync(string ip) =>
        WithClientIp(_factory.CreateClient(), ip).PostAsJsonAsync("/api/admin/auth/login",
            new LoginRequest { Email = DbSeeder.SiteAdminEmail, Password = "not-the-password" });
}
