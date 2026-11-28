using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Data;

namespace ObiKargo.Api.Features.Support;

/// <summary>
/// Ticket numbers look like <c>DT-000123</c>: "DT-", then six random digits. The unique index on
/// <c>SupportTicket.TicketNumber</c> is the final guard.
/// </summary>
public static class TicketNumberGenerator
{
    public const string Prefix = "DT-";
    private const int MaxAttempts = 10;

    public static string Create(int number)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, 999_999);
        return string.Create(CultureInfo.InvariantCulture, $"{Prefix}{number:000000}");
    }

    /// <summary>Picks a random number no ticket uses yet.</summary>
    /// <exception cref="InvalidOperationException">No free number was found after several attempts.</exception>
    public static async Task<string> GenerateAsync(AppDbContext db, CancellationToken ct = default)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var candidate = Create(RandomNumberGenerator.GetInt32(0, 1_000_000));
            if (!await db.SupportTickets.AnyAsync(t => t.TicketNumber == candidate, ct))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not find a free ticket number.");
    }
}
