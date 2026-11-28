using System.Net;
using System.Text.Json;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The live API sits behind Cloudflare Tunnel (and the UIs' nginx), which pass the public scheme and host in
/// X-Forwarded-* headers. The OpenAPI document advertises the request's origin as its server, so Swagger UI's
/// "Try it out" only calls back to the page's own origin when those headers are honoured.
/// </summary>
public class ProxyHeadersTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task OpenApi_document_advertises_the_forwarded_origin()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "obikargo.co");

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var server = Assert.Single(document.RootElement.GetProperty("servers").EnumerateArray());
        Assert.Equal("https://obikargo.co/", server.GetProperty("url").GetString());
    }

    [Fact]
    public async Task Without_forwarded_headers_the_document_keeps_the_request_origin()
    {
        // A direct (development) request carries no proxy headers and must stay untouched.
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var server = Assert.Single(document.RootElement.GetProperty("servers").EnumerateArray());
        Assert.Equal("http://localhost/", server.GetProperty("url").GetString());
    }
}
