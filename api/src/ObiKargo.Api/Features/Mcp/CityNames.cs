using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;

namespace ObiKargo.Api.Features.Mcp;

/// <summary>A city found by the name a model wrote.</summary>
public sealed record CityRef(int Id, string Name);

/// <summary>
/// Finds cities by name for the MCP tools. A model has no idea of city ids, so it writes names: sometimes without the
/// capital, sometimes without Turkish letters. Names are therefore compared after both sides are reduced to plain
/// lower-case ASCII letters.
/// </summary>
public static class CityNames
{
    /// <summary>
    /// Cities whose name equals the given one, or else whose name reads the same once case and Turkish letters are
    /// ignored. An exact match wins, so a name that exists as written is never ambiguous.
    /// </summary>
    public static async Task<IReadOnlyList<CityRef>> FindAsync(AppDbContext db, string name, CancellationToken ct)
    {
        var written = name.Trim();
        if (written.Length == 0)
        {
            return [];
        }

        // The geography is 81 rows and rarely changes; reading it per call keeps the match in one place and in C#,
        // where it behaves the same on SQL Server and on the test database.
        var cities = await db.Cities
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CityRef(c.Id, c.Name))
            .ToListAsync(ct);

        var exact = cities.Where(c => string.Equals(c.Name, written, StringComparison.Ordinal)).ToList();
        if (exact.Count > 0)
        {
            return exact;
        }

        var key = Fold(written);
        return cities.Where(c => Fold(c.Name) == key).ToList();
    }

    /// <summary>
    /// Lower-case ASCII: "İstanbul", "ISTANBUL" and "istanbul" all give "istanbul"; "Ağrı" and "Agri" both give "agri".
    /// </summary>
    internal static string Fold(string name)
    {
        var builder = new System.Text.StringBuilder(name.Length);
        foreach (var c in name)
        {
            builder.Append(c switch
            {
                'İ' or 'ı' or 'I' => 'i',
                'Ş' or 'ş' => 's',
                'Ğ' or 'ğ' => 'g',
                'Ç' or 'ç' => 'c',
                'Ö' or 'ö' => 'o',
                'Ü' or 'ü' => 'u',
                _ => char.ToLowerInvariant(c),
            });
        }

        return builder.ToString();
    }
}
