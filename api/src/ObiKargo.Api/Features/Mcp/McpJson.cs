using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ObiKargo.Api.Common;

namespace ObiKargo.Api.Features.Mcp;

/// <summary>The few JSON helpers the MCP tools need to hand a model small, unambiguous payloads.</summary>
internal static class McpJson
{
    /// <summary>
    /// Lower-case names as written and nothing for a value that is absent. Turkish letters and the "+" of the time
    /// offset stay themselves: the text is read by a model, not embedded in a page, so escaping them would only make
    /// it longer.
    /// </summary>
    private static readonly JsonSerializerOptions Compact = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly string OffsetText =
        $"{(IstanbulTime.Offset < TimeSpan.Zero ? "-" : "+")}{Math.Abs(IstanbulTime.Offset.Hours):00}:{Math.Abs(IstanbulTime.Offset.Minutes):00}";

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Compact);

    /// <summary>
    /// <c>2026-11-29T08:00+03:00</c>: the instant as read on a clock in Turkey. The offset is part of the text so that
    /// the model cannot mistake the time for UTC.
    /// </summary>
    public static string TurkeyTime(DateTime utc) =>
        (utc + IstanbulTime.Offset).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture) + OffsetText;
}
