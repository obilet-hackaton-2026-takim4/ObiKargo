using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;

namespace ObiKargo.Api.Features.Orders;

/// <summary>
/// Tracking numbers look like <c>OBK2611280001</c>: "OBK", the Turkey-local order date as <c>yyMMdd</c>, then four
/// random digits (13 characters, always upper case). The unique index on <c>Order.TrackingNumber</c> is the final guard.
/// </summary>
public static class TrackingNumberGenerator
{
    public const string Prefix = "OBK";
    private const int MaxAttempts = 10;

    public static string Create(DateTime nowUtc, int suffix)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(suffix);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(suffix, 9999);

        var day = IstanbulTime.LocalDate(nowUtc);
        return string.Create(CultureInfo.InvariantCulture, $"{Prefix}{day:yyMMdd}{suffix:0000}");
    }

    /// <summary>Picks a random number for the day that no order uses yet.</summary>
    /// <exception cref="InvalidOperationException">No free number was found after several attempts.</exception>
    public static async Task<string> GenerateAsync(AppDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var candidate = Create(nowUtc, RandomNumberGenerator.GetInt32(0, 10_000));
            if (!await db.Orders.AnyAsync(o => o.TrackingNumber == candidate, ct))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not find a free tracking number.");
    }
}
