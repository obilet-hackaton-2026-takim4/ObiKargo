using System.Net;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The Capacitor mobile app (mobile/) serves the web build from a local origin and calls the
/// live API cross-origin, so both WebView origins must pass CORS. Other origins must not.
/// </summary>
public class MobileCorsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("capacitor://localhost")] // iOS WebView
    [InlineData("https://localhost")] // Android WebView
    public async Task Mobile_app_origins_pass_the_preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/public/orders");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task Mobile_app_origin_is_allowed_on_a_real_request()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/public/cities");
        request.Headers.Add("Origin", "capacitor://localhost");

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("capacitor://localhost", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task Unknown_origin_gets_no_cors_header()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/public/cities");
        request.Headers.Add("Origin", "https://example.com");

        var response = await factory.CreateClient().SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
