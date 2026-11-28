namespace ObiKargo.Api.Infrastructure.Llm;

/// <summary>A tool offered to the model. The schema is a JSON object definition.</summary>
public sealed record LlmTool(string Name, string Description, string ParametersJsonSchema);

/// <summary>A tool call the model wants executed.</summary>
public sealed record LlmToolCall(string Id, string Name, string ArgumentsJson);

/// <summary>
/// One conversation turn. Assistant turns may carry tool calls; turns with the "tool" role carry the tool call id and
/// its result. Mirrors the OpenAI chat-completions wire format so the client maps 1:1.
/// </summary>
public sealed record LlmRequestMessage(
    string Role,
    string? Content = null,
    IReadOnlyList<LlmToolCall>? ToolCalls = null,
    string? ToolCallId = null);

/// <summary>The model's answer: text and/or tool calls it wants executed.</summary>
public sealed record LlmChatResult(string Content, IReadOnlyList<LlmToolCall> ToolCalls);

/// <summary>
/// The provider could not be reached or rejected the request (missing key, timeout, HTTP error). Callers fall back to
/// the rule-based assistant instead of failing the chat.
/// </summary>
public sealed class LlmUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Thin chat-completions client over an OpenAI-compatible endpoint (z.ai, GLM). Workstream C's support chat is the
/// only caller; it never lets the raw API shape leak further.
/// </summary>
public interface ILlmClient
{
    /// <exception cref="LlmUnavailableException">The endpoint is unreachable or rejected the request.</exception>
    Task<LlmChatResult> ChatAsync(
        IReadOnlyList<LlmRequestMessage> messages,
        IReadOnlyList<LlmTool>? tools = null,
        CancellationToken ct = default);
}
