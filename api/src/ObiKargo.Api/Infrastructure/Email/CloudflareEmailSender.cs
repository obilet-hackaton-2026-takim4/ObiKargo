using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ObiKargo.Api.Infrastructure.Email;

/// <summary>
/// Sends e-mail through the Cloudflare Worker relay. The worker contract:
/// POST {Endpoint} with header x-api-key and JSON body {to, subject, html, text};
/// 200 {"messageId": "..."} means sent, anything else failed with {"error": "...", "code": ...}.
/// The worker validates and forwards {to, subject, html} and ignores the plain-text alternative in
/// text, so sending it changes nothing on the relay side.
/// Callers catch the thrown <see cref="InvalidOperationException"/> and log it.
/// </summary>

public sealed class CloudflareEmailSender(HttpClient http, IOptions<CloudflareEmailOptions> options) : IEmailSender
{
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(SendTimeout);

        using var request = BuildRequest(message, options.Value);
        using var response = await http.SendAsync(request, timeoutCts.Token);
        var body = await response.Content.ReadAsStringAsync(timeoutCts.Token);

        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw new InvalidOperationException(
            $"The Cloudflare e-mail relay returned {(int)response.StatusCode} {response.StatusCode}: {ReadError(body) ?? body}");
    }

    /// <summary>Builds the relay request separately so tests can assert URL, headers and JSON body.</summary>
    internal static HttpRequestMessage BuildRequest(EmailMessage message, CloudflareEmailOptions options)
    {
        var payload = new { to = message.To, subject = message.Subject, html = message.HtmlBody, text = message.TextBody };
        var request = new HttpRequestMessage(HttpMethod.Post, options.Endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("x-api-key", options.Secret);
        return request;
    }

    /// <summary>Returns the error field of a failure body, or null when the body is not usable JSON.</summary>
    private static string? ReadError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String
                    ? error.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
