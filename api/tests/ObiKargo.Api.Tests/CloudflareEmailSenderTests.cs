using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Infrastructure.Email;

namespace ObiKargo.Api.Tests;

public class CloudflareEmailSenderTests
{
    private const string Endpoint = "https://rel.obikargo.example.workers.dev/send";
    private const string Secret = "unit-test-secret";

    private static CloudflareEmailOptions RelayOptions() => new() { Endpoint = Endpoint, Secret = Secret };

    private static CloudflareEmailSender CreateSender(HttpMessageHandler handler) =>
        new(new HttpClient(handler), Options.Create(RelayOptions()));

    private static EmailMessage Message() => new(
        "ayse.yilmaz@example.com",
        "Kargonuz yola çıktı — ücret ve teslim bilgisi",
        "<p>Teşekkür ederiz, kargonuz Cumartesi günü teslim edilecek.</p>",
        "Teşekkür ederiz, kargonuz Cumartesi günü teslim edilecek.");

    [Fact]
    public void BuildRequest_PostsToEndpointWithApiKeyHeader()
    {
        using var request = CloudflareEmailSender.BuildRequest(Message(), RelayOptions());

        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(Endpoint, request.RequestUri!.ToString());
        Assert.Equal(Secret, request.Headers.GetValues("x-api-key").Single());
        Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task BuildRequest_BodyHasLowercaseFieldsAndKeepsTurkishText()
    {
        using var request = CloudflareEmailSender.BuildRequest(Message(), RelayOptions());
        var body = await request.Content!.ReadAsStringAsync();

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal("ayse.yilmaz@example.com", root.GetProperty("to").GetString());
        Assert.Equal("Kargonuz yola çıktı — ücret ve teslim bilgisi", root.GetProperty("subject").GetString());
        Assert.Equal("<p>Teşekkür ederiz, kargonuz Cumartesi günü teslim edilecek.</p>", root.GetProperty("html").GetString());
        Assert.Equal("Teşekkür ederiz, kargonuz Cumartesi günü teslim edilecek.", root.GetProperty("text").GetString());

        // System.Text.Json escapes non-ASCII characters by default, so the Turkish text
        // is verified through the decoded values above, not the raw request body.
    }

    [Fact]
    public async Task SendAsync_SuccessWithMessageId_DoesNotThrow()
    {
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, """{"messageId":"msg-42"}"""));
        var sender = CreateSender(handler);

        var exception = await Record.ExceptionAsync(() => sender.SendAsync(Message()));

        Assert.Null(exception);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal(Endpoint, handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task SendAsync_RelayFailure_ThrowsWithStatusAndErrorText()
    {
        var handler = new StubHandler(_ => Response(HttpStatusCode.BadGateway,
            """{"error":"E-posta gönderilemedi","code":null}"""));
        var sender = CreateSender(handler);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(Message()));

        Assert.Contains("502", exception.Message);
        Assert.Contains("E-posta gönderilemedi", exception.Message);
    }

    [Fact]
    public async Task SendAsync_NetworkError_Throws()
    {
        var sender = CreateSender(new ThrowingHandler());

        await Assert.ThrowsAsync<HttpRequestException>(() => sender.SendAsync(Message()));
    }

    private static HttpResponseMessage Response(HttpStatusCode statusCode, string json) => new(statusCode)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json"),
    };

    /// <summary>Fake transport that records the outgoing request and returns a canned response.</summary>
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            return Task.FromResult(responder(request));
        }
    }

    /// <summary>Fake transport that simulates a network outage.</summary>
    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => throw new HttpRequestException("Connection refused (simulated)");
    }
}
