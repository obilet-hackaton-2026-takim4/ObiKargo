using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ObiKargo.Api.Infrastructure.Llm;

/// <summary>Chat-completions client for the z.ai (GLM) OpenAI-compatible endpoint.</summary>
public sealed class ZaiLlmClient(HttpClient http, IOptions<LlmOptions> options) : ILlmClient
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    public async Task<LlmChatResult> ChatAsync(
        IReadOnlyList<LlmRequestMessage> messages,
        IReadOnlyList<LlmTool>? tools = null,
        CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = options.Value.Model,
            ["max_tokens"] = options.Value.MaxOutputTokens,
            ["messages"] = messages.Select(ToJson).ToArray(),
        };
        if (tools is { Count: > 0 })
        {
            payload["tools"] = tools.Select(ToolToJson).ToArray();
        }

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("chat/completions", payload, Wire, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            throw new LlmUnavailableException("The chat-completions endpoint could not be reached.", ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new LlmUnavailableException($"The chat-completions endpoint returned {(int)response.StatusCode}.");
        }

        using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct)
            ?? throw new LlmUnavailableException("The chat-completions endpoint returned an empty body.");

        var message = document.RootElement.GetProperty("choices")[0].GetProperty("message");
        var content = message.TryGetProperty("content", out var contentElement)
            && contentElement.ValueKind == JsonValueKind.String
                ? contentElement.GetString()
                : null;

        var calls = new List<LlmToolCall>();
        if (message.TryGetProperty("tool_calls", out var callsElement) && callsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var call in callsElement.EnumerateArray())
            {
                calls.Add(new LlmToolCall(
                    call.GetProperty("id").GetString() ?? string.Empty,
                    call.GetProperty("function").GetProperty("name").GetString() ?? string.Empty,
                    call.GetProperty("function").GetProperty("arguments").GetString() ?? "{}"));
            }
        }

        return new LlmChatResult(content ?? string.Empty, calls);
    }

    private static Dictionary<string, object?> ToJson(LlmRequestMessage message)
    {
        var json = new Dictionary<string, object?> { ["role"] = message.Role };
        if (message.Content is not null)
        {
            json["content"] = message.Content;
        }
        if (message.ToolCalls is { Count: > 0 })
        {
            json["tool_calls"] = message.ToolCalls.Select(ToJson).ToArray();
        }
        if (message.ToolCallId is not null)
        {
            json["tool_call_id"] = message.ToolCallId;
        }

        return json;
    }

    private static Dictionary<string, object?> ToJson(LlmToolCall call) => new()
    {
        ["id"] = call.Id,
        ["type"] = "function",
        ["function"] = new Dictionary<string, object?> { ["name"] = call.Name, ["arguments"] = call.ArgumentsJson },
    };

    private static Dictionary<string, object?> ToolToJson(LlmTool tool) => new()
    {
        ["type"] = "function",
        ["function"] = new Dictionary<string, object?>
        {
            ["name"] = tool.Name,
            ["description"] = tool.Description,
            ["parameters"] = JsonSerializer.Deserialize<JsonElement>(tool.ParametersJsonSchema),
        },
    };
}
