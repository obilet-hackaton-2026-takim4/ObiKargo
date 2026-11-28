using System.Text;
using ObiKargo.Api.Features.Orders;

namespace ObiKargo.Api.Features.Simulation;

/// <summary>
/// Made-up senders and receivers for simulated orders. Names are random combinations of common Turkish first names and
/// surnames (fictional people), e-mails use the reserved example.com domain and card details are never set.
/// </summary>
public static class FakeCustomers
{
    private static readonly string[] FirstNames =
    [
        "Ayşe", "Fatma", "Zeynep", "Elif", "Merve", "Esra", "Derya", "Selin", "Gül", "Hülya", "Ece", "Büşra",
        "Mehmet", "Ahmet", "Mustafa", "Ali", "Hüseyin", "Emre", "Burak", "Murat", "Oğuz", "Serkan", "Kerem", "Cem",
    ];

    private static readonly string[] LastNames =
    [
        "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Aslan",
        "Çetin", "Kara", "Koç", "Kurt", "Özkan", "Şimşek", "Polat", "Korkmaz", "Erdem", "Güneş", "Aksoy", "Tekin",
    ];

    private static readonly string[] Descriptions =
    [
        "Kitap kolisi", "Giyim", "Yedek parça", "Ev eşyası", "Evrak", "Oyuncak", "Mutfak eşyası", "Kumaş topu",
        "El yapımı reçel", "Elektronik aksesuar", "Bebek eşyası", "Spor malzemesi",
    ];

    public static BookingRequest Booking(int tripId, int fromStopId, int toStopId, Random random)
    {
        var (senderFirst, senderLast) = Person(random);
        var (receiverFirst, receiverLast) = Person(random);

        return new BookingRequest(
            TripId: tripId,
            FromStopId: fromStopId,
            ToStopId: toStopId,
            Kg: Math.Round(1m + (decimal)random.NextDouble() * 29m, 1),
            Desi: Math.Round(1m + (decimal)random.NextDouble() * 39m, 1),
            Description: Descriptions[random.Next(Descriptions.Length)],
            SenderFullName: $"{senderFirst} {senderLast}",
            SenderPhone: Phone(random),
            SenderEmail: $"{Ascii(senderFirst)}.{Ascii(senderLast)}{random.Next(10, 1000)}@example.com",
            ReceiverFullName: $"{receiverFirst} {receiverLast}",
            ReceiverPhone: Phone(random),
            CardLast4: null,
            IsSimulated: true);
    }

    private static (string First, string Last) Person(Random random) =>
        (FirstNames[random.Next(FirstNames.Length)], LastNames[random.Next(LastNames.Length)]);

    private static string Phone(Random random) =>
        $"+90 5{random.Next(30, 60)} {random.Next(100, 1000)} {random.Next(10, 100)} {random.Next(10, 100)}";

    /// <summary>"Şimşek" becomes "simsek" for the e-mail local part.</summary>
    private static string Ascii(string value)
    {
        // Mapped by hand: culture data (tr-TR) may be missing in slim container images.
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            builder.Append(c switch
            {
                'ç' or 'Ç' => 'c',
                'ğ' or 'Ğ' => 'g',
                'ı' or 'İ' => 'i',
                'ö' or 'Ö' => 'o',
                'ş' or 'Ş' => 's',
                'ü' or 'Ü' => 'u',
                _ => char.ToLowerInvariant(c),
            });
        }

        return builder.ToString();
    }
}
