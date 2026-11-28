namespace ObiKargo.Api.Infrastructure.Llm;

/// <summary>
/// Settings for the support assistant's model. The endpoint is OpenAI-compatible (chat completions), so switching
/// provider is a configuration change. Workstream C implements the client (ILlmClient) on top of these.
/// </summary>
public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    public string BaseUrl { get; set; } = "https://api.z.ai/api/coding/paas/v4";
    /// <summary>Comes from the ZAI_API_KEY secret. Empty means "assistant runs in rule-based fallback mode".</summary>
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "glm-5.3-flash";
    public int MaxOutputTokens { get; set; } = 600;
    public int TimeoutSeconds { get; set; } = 20;
}
