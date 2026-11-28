using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Tracking;
using ObiKargo.Api.Infrastructure.Llm;

namespace ObiKargo.Api.Features.Support;

public interface ISupportChatService
{
    Task<ChatResponse> ReplyAsync(ChatRequest request, CancellationToken ct = default);
}

/// <summary>
/// The support chat: a short Turkish system prompt, two server-side tools (shipment lookup via A's tracking service,
/// opening a ticket) and a rule-based fallback when the model is unavailable, so the demo never stalls.
/// </summary>
public sealed partial class SupportChatService(
    ILlmClient llm,
    IOptions<LlmOptions> llmOptions,
    ITrackingService tracking,
    SupportTicketService tickets) : ISupportChatService
{
    private const int MaxToolRounds = 3;
    private const int MaxHistoryMessages = 12;

    private const string SystemPrompt =
        """
        Sen ObiKargo'nun canlı destek asistanısın. ObiKargo, otobüs firmalarının seferlerindeki boş bagaj kapasitesiyle
        şehirler arası kargo taşır. Yalnızca şu konularda yardım et: site kullanımı, gönderi takibi, kargo kuralları,
        fiyat ve ölçüm farkı (beyan edilen ile gerçek ölçüm arasındaki fark ek ücret ya da iade olur). Bu konuların
        dışındaki istekleri kibarca reddet ve sohbeti bu konulara çevir. Kısa ve net Türkçe yanıt ver.
        Gönderi sorulduğunda mutlaka track_shipment aracını kullan; takip numaraları OBK ile başlar ve 10 rakamla devam eder.
        Müşteri bir sorununu çözemediysen ve ad ile e-posta vermişse open_ticket aracıyla destek talebi aç.
        """;

    private static readonly LlmTool TrackShipmentTool = new(
        "track_shipment",
        "Takip numarasıyla gönderinin güncel durumunu sorgular.",
        """{"type":"object","properties":{"trackingNumber":{"type":"string","description":"OBK ile başlayan takip numarası"}},"required":["trackingNumber"]}""");

    private static readonly LlmTool OpenTicketTool = new(
        "open_ticket",
        "Müşteri adına destek talebi açar. Yalnızca ad, e-posta, konu ve mesaj tamken kullan.",
        """{"type":"object","properties":{"fullName":{"type":"string"},"email":{"type":"string"},"phone":{"type":"string"},"trackingNumber":{"type":"string"},"subject":{"type":"string"},"message":{"type":"string"}},"required":["fullName","email","subject","message"]}""");

    private static readonly JsonSerializerOptions ToolJson = new(JsonSerializerDefaults.Web);

    [GeneratedRegex(@"obk\d{10}", RegexOptions.IgnoreCase)]
    private static partial Regex TrackingNumberPattern();

    private sealed record ToolOutcome(string Content, TrackingResult? Tracking, string? TicketNumber);

    public async Task<ChatResponse> ReplyAsync(ChatRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(llmOptions.Value.ApiKey))
        {
            return await FallbackReplyAsync(request, ct);
        }

        try
        {
            return await ReplyWithModelAsync(request, ct);
        }
        catch (LlmUnavailableException)
        {
            // The demo must never stall on a quota or outage.
            return await FallbackReplyAsync(request, ct);
        }
    }

    private async Task<ChatResponse> ReplyWithModelAsync(ChatRequest request, CancellationToken ct)
    {
        TrackingResult? trackingCard = null;
        string? ticketNumber = null;

        var history = new List<LlmRequestMessage> { new("system", SystemPrompt) };
        history.AddRange(request.Messages.TakeLast(MaxHistoryMessages).Select(m => new LlmRequestMessage(m.Role, m.Content)));

        for (var round = 0; round < MaxToolRounds; round++)
        {
            var result = await llm.ChatAsync(history, [TrackShipmentTool, OpenTicketTool], ct);
            if (result.ToolCalls.Count == 0)
            {
                return new ChatResponse(result.Content, trackingCard, ticketNumber);
            }

            history.Add(new LlmRequestMessage("assistant", result.Content, result.ToolCalls));
            foreach (var call in result.ToolCalls)
            {
                var outcome = await ExecuteToolAsync(call, ct);
                trackingCard ??= outcome.Tracking;
                ticketNumber ??= outcome.TicketNumber;
                history.Add(new LlmRequestMessage("tool", outcome.Content, ToolCallId: call.Id));
            }
        }

        // The model kept calling tools; answer from what we already know instead of looping forever.
        return new ChatResponse(
            trackingCard is not null
                ? $"Gönderinizi buldum: {trackingCard.StatusText}."
                : "Şu anda yanıt oluşturamadım. Lütfen tekrar deneyin ya da bir destek talebi açın.",
            trackingCard,
            ticketNumber);
    }

    private async Task<ToolOutcome> ExecuteToolAsync(LlmToolCall call, CancellationToken ct)
    {
        switch (call.Name)
        {
            case "track_shipment":
            {
                var number = GetStringArgument(call, "trackingNumber");
                if (string.IsNullOrWhiteSpace(number))
                {
                    return new ToolOutcome("""{"found":false,"error":"trackingNumber eksik"}""", null, null);
                }

                var result = await tracking.FindAsync(number, ct);
                if (result is null)
                {
                    return new ToolOutcome("""{"found":false}""", null, null);
                }

                var card = JsonSerializer.Serialize(new Dictionary<string, object?>
                {
                    ["found"] = true,
                    ["trackingNumber"] = result.TrackingNumber,
                    ["status"] = result.Status,
                    ["statusText"] = result.StatusText,
                    ["company"] = result.CompanyName,
                    ["from"] = result.From.CityName,
                    ["to"] = result.To.CityName,
                    ["estimatedArrivalAt"] = result.EstimatedArrivalAt,
                    ["cargo"] = new Dictionary<string, object?>
                    {
                        ["declaredKg"] = result.Cargo.DeclaredKg,
                        ["declaredDesi"] = result.Cargo.DeclaredDesi,
                        ["actualKg"] = result.Cargo.ActualKg,
                        ["actualDesi"] = result.Cargo.ActualDesi,
                        ["priceDifference"] = result.Cargo.PriceDifference,
                    },
                }, ToolJson);
                return new ToolOutcome(card, result, null);
            }

            case "open_ticket":
            {
                var ticketRequest = new CreateTicketRequest
                {
                    FullName = GetStringArgument(call, "fullName") ?? string.Empty,
                    Email = GetStringArgument(call, "email") ?? string.Empty,
                    Phone = GetStringArgument(call, "phone"),
                    TrackingNumber = GetStringArgument(call, "trackingNumber"),
                    Subject = GetStringArgument(call, "subject") ?? string.Empty,
                    Message = GetStringArgument(call, "message") ?? string.Empty,
                };
                var created = await tickets.CreateAsync(ticketRequest, TicketSource.Chat, ct);
                return created.Succeeded
                    ? new ToolOutcome(JsonSerializer.Serialize(new { created = true, ticketNumber = created.TicketNumber }, ToolJson), null, created.TicketNumber)
                    : new ToolOutcome("""{"created":false,"error":"bilinmeyen takip numarasi"}""", null, null);
            }

            default:
                return new ToolOutcome("""{"error":"bilinmeyen arac"}""", null, null);
        }
    }

    private async Task<ChatResponse> FallbackReplyAsync(ChatRequest request, CancellationToken ct)
    {
        var lastUserMessage = request.Messages.Last(m => m.Role == "user").Content;
        var match = TrackingNumberPattern().Match(lastUserMessage);
        if (!match.Success)
        {
            return new ChatResponse(
                "Merhaba! Size nasıl yardımcı olabilirim? Takip numaranız varsa gönderinizi hemen sorgulayabilirim; " +
                "sorun çözülmezse bir destek talebi açabilirsiniz.",
                null,
                null);
        }

        var result = await tracking.FindAsync(match.Value, ct);
        if (result is null)
        {
            return new ChatResponse(
                $"\"{match.Value.ToUpperInvariant()}\" numaralı gönderi bulunamadı. Numarayı kontrol edip tekrar deneyin.",
                null,
                null);
        }

        return new ChatResponse(
            $"Gönderinizi buldum: {result.StatusText}. Güncel durumu aşağıdaki kartta görebilirsiniz.",
            result,
            null);
    }

    /// <summary>Reads a string argument out of the tool call's JSON; null when missing or malformed.</summary>
    private static string? GetStringArgument(LlmToolCall call, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(call.ArgumentsJson);
            return document.RootElement.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
