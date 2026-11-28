using System.Text.Json;
using System.Text.Json.Serialization;

namespace ObiKargo.Api.Domain.Insurance;

/// <summary>One insurance product sold at checkout (A9). Fixed fee, no policy document, no claim flow.</summary>
/// <param name="Code">Stable identifier the client sends, e.g. "cancellation".</param>
/// <param name="Name">Turkish label ready to display.</param>
/// <param name="Description">Turkish one-line coverage text ready to display.</param>
/// <param name="CoverageLimit">Upper bound of the compensation, null when the cover is a refund of the paid price.</param>
public sealed record InsuranceProduct(string Code, string Name, string Description, decimal Fee, decimal? CoverageLimit);

/// <summary>Insurance bought with an order, frozen at purchase time so later catalog changes do not alter it.</summary>
public sealed record OrderInsuranceLine(string Code, string Name, decimal Fee);

/// <summary>
/// The insurance products and the one place that turns a selection into fees. Deliberately narrow: two fixed-fee
/// covers, independent of the cargo price, so the measurement after drop-off never changes them.
/// </summary>
public static class InsuranceCatalog
{
    public const string Cancellation = "cancellation";
    public const string Damage = "damage";

    public static IReadOnlyList<InsuranceProduct> Products { get; } =
    [
        new(
            Cancellation,
            "İptal ve iade güvencesi",
            "Gönderi otobüse yüklenmeden iptal edilirse kargo ücretinin tamamı kartınıza iade edilir.",
            14.90m,
            null),
        new(
            Damage,
            "Hasar güvencesi",
            "Taşıma sırasında gönderinize zarar gelirse 3.000 TL'ye kadar zararınız tazmin edilir.",
            29.90m,
            3000m),
    ];

    public static InsuranceProduct? Find(string code) =>
        Products.FirstOrDefault(p => string.Equals(p.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The lines for the selected codes in catalog order, duplicates removed. Returns null when a code is unknown.
    /// </summary>
    public static IReadOnlyList<OrderInsuranceLine>? Resolve(IEnumerable<string>? codes)
    {
        var selected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var code in codes ?? [])
        {
            if (string.IsNullOrWhiteSpace(code) || Find(code) is not { } product)
            {
                return null;
            }

            selected.Add(product.Code);
        }

        return Products
            .Where(p => selected.Contains(p.Code))
            .Select(p => new OrderInsuranceLine(p.Code, p.Name, p.Fee))
            .ToList();
    }

    public static decimal TotalFee(IEnumerable<OrderInsuranceLine> lines) => lines.Sum(l => l.Fee);
}

/// <summary>
/// Shape of <see cref="Order.ExtrasJson"/>: the upsells bought with the order. Null column = nothing bought.
/// </summary>
public sealed class OrderExtras
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public List<OrderInsuranceLine> Insurance { get; set; } = [];

    /// <summary>The JSON to store, or null when nothing was bought.</summary>
    public static string? Serialize(IReadOnlyList<OrderInsuranceLine> insurance) =>
        insurance.Count == 0 ? null : JsonSerializer.Serialize(new OrderExtras { Insurance = [.. insurance] }, JsonOptions);

    /// <summary>The insurance stored on an order; empty when the column is null.</summary>
    public static IReadOnlyList<OrderInsuranceLine> Insurances(string? extrasJson)
    {
        if (string.IsNullOrWhiteSpace(extrasJson))
        {
            return [];
        }

        return JsonSerializer.Deserialize<OrderExtras>(extrasJson, JsonOptions)?.Insurance ?? [];
    }
}
