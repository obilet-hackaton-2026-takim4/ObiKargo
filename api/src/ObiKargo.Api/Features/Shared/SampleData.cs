using ObiKargo.Api.Common;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;
using ObiKargo.Api.Features.Tracking;
using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Shared;

/// <summary>
/// TEMPORARY. Hard-coded responses so the web and admin apps can be built before the real queries exist.
/// Every endpoint that still returns something from here carries a TODO(A) or TODO(C) comment.
/// Delete a method when its endpoint goes live, and delete this file when it is empty.
/// All names are fictional.
/// </summary>
public static class SampleData
{
    public const string TrackingNumber = "OBK2611280001";
    public const string TicketNumber = "DT-000123";
    private const string Currency = "TRY";

    /// <summary>08:30 local time on the given day, as UTC.</summary>
    private static DateTime Departure(DateOnly day) => IstanbulTime.ToUtc(day, new TimeOnly(8, 30));

    private static DateOnly Today => IstanbulTime.LocalDate(DateTime.UtcNow);

    private static List<StopInfo> Stops(DateTime departure) =>
    [
        new(1001, 0, "Esenler Otogarı", "İstanbul", "Bayrampaşa", null, departure),
        new(1002, 1, "İzmit Otogarı", "Kocaeli", "İzmit", departure.AddMinutes(95), departure.AddMinutes(105)),
        new(1003, 2, "Bolu Otogarı", "Bolu", "Merkez", departure.AddMinutes(225), departure.AddMinutes(240)),
        new(1004, 3, "AŞTİ", "Ankara", "Yenimahalle", departure.AddMinutes(375), null),
    ];

    public static TrackingResult Tracking()
    {
        var departure = Departure(Today);
        var stops = Stops(departure);
        return new TrackingResult(
            TrackingNumber,
            nameof(OrderStatus.InTransit),
            "Yolda",
            "Anadolu Yıldızı Turizm",
            stops[0],
            stops[3],
            stops[3].ArrivalAt!.Value,
            new TrackedCargo(12m, 18m, 13.5m, 18m, 0m),
            [
                new(nameof(ShipmentEventType.OrderCreated), "Sipariş oluşturuldu", "Ödeme alındı.", departure.AddHours(-20), null, null, null),
                new(nameof(ShipmentEventType.AcceptedAtStation), "Kargo teslim alındı", "Ölçüm yapıldı: 13,5 kg, 18 desi.", departure.AddMinutes(-50), "İstanbul", "Bayrampaşa", "Esenler Otogarı"),
                new(nameof(ShipmentEventType.LoadedOnBus), "Otobüse yüklendi", null, departure.AddMinutes(-10), "İstanbul", "Bayrampaşa", "Esenler Otogarı"),
                new(nameof(ShipmentEventType.DepartedStop), "Yola çıktı", null, departure, "İstanbul", "Bayrampaşa", "Esenler Otogarı"),
                new(nameof(ShipmentEventType.ArrivedAtStop), "Ara durağa ulaştı", null, departure.AddMinutes(95), "Kocaeli", "İzmit", "İzmit Otogarı"),
            ]);
    }
}
