using ObiKargo.Api.Common;
using ObiKargo.Api.Features.Admin.Buses;
using ObiKargo.Api.Features.Admin.Companies;
using ObiKargo.Api.Features.Admin.Reports;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Admin.Tariffs;
using ObiKargo.Api.Features.Admin.Tickets;
using ObiKargo.Api.Features.Admin.Trips;
using ObiKargo.Api.Features.Admin.Users;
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

    public static IReadOnlyList<TripSearchResult> SearchResults(DateOnly day)
    {
        var first = Stops(Departure(day));
        var second = Stops(Departure(day).AddHours(5));
        return
        [
            new(501, new CompanyRef(1, "Anadolu Yıldızı Turizm"), new BusRef("Mercedes-Benz", "Travego 16"),
                first[0], first[3], 375, first, 420m, 610m, 285.50m, Currency),
            new(502, new CompanyRef(2, "Bozkır Ekspres"), new BusRef("MAN", "Lion's Coach"),
                second[0], second[3], 375, second, 180m, 240m, 312.00m, Currency),
        ];
    }

    public static OrderConfirmation OrderConfirmation() => new(9001, TrackingNumber, 285.50m, Currency, nameof(OrderStatus.Paid));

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

    public static IReadOnlyList<TripListItem> AdminTrips()
    {
        var departure = Departure(Today);
        return
        [
            new(501, 1, "Anadolu Yıldızı Turizm", "34 OBK 101", "Mercedes-Benz Travego 16", "İstanbul - Kocaeli - Bolu - Ankara",
                departure, departure.AddMinutes(375), nameof(TripStatus.Scheduled), 4, 72, 310m, 455m),
            new(503, 1, "Anadolu Yıldızı Turizm", "34 OBK 102", "Setra S 517 HD", "Ankara - Bolu - Kocaeli - İstanbul",
                departure.AddHours(6), departure.AddHours(6).AddMinutes(380), nameof(TripStatus.Scheduled), 4, 41, 95m, 120m),
        ];
    }

    public static TripDetail AdminTripDetail()
    {
        var trip = AdminTrips()[0];
        var departure = trip.DepartureAt;
        return new TripDetail(
            trip,
            [
                new(1001, 0, 1, "Esenler Otogarı", "İstanbul", "Bayrampaşa", null, departure, 0),
                new(1002, 1, 5, "İzmit Otogarı", "Kocaeli", "İzmit", departure.AddMinutes(95), departure.AddMinutes(105), 110),
                new(1003, 2, 8, "Bolu Otogarı", "Bolu", "Merkez", departure.AddMinutes(225), departure.AddMinutes(240), 260),
                new(1004, 3, 10, "AŞTİ", "Ankara", "Yenimahalle", departure.AddMinutes(375), null, 450),
            ],
            [
                new(0, 33, 310m, 455m, 1265m, 1855m),
                new(1, 30, 250m, 380m, 1400m, 2020m),
                new(2, 26, 250m, 380m, 1500m, 2140m),
            ]);
    }

    public static IReadOnlyList<BusModelDto> BusModels() =>
    [
        new(1, "Mercedes-Benz", "Travego 16", 46, 2400m, 3300m),
        new(2, "Mercedes-Benz", "Tourismo 15", 46, 2200m, 3000m),
        new(3, "MAN", "Lion's Coach", 50, 2500m, 3500m),
        new(4, "Setra", "S 517 HD", 54, 2800m, 4000m),
        new(5, "Setra", "S 516 HD", 50, 2600m, 3700m),
    ];

    public static IReadOnlyList<BusDto> Buses() =>
    [
        new(1, 1, "Anadolu Yıldızı Turizm", "34 OBK 101", BusModels()[0], true),
        new(2, 1, "Anadolu Yıldızı Turizm", "34 OBK 102", BusModels()[3], true),
    ];

    public static IReadOnlyList<TariffDto> Tariffs() =>
    [
        new(1, 1, "Anadolu Yıldızı Turizm", "Standart Tarife", 60m, 4.5m, 0.012m, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), true),
    ];

    public static IReadOnlyList<ShipmentListItem> Shipments()
    {
        var departure = Departure(Today);
        return
        [
            new(9001, TrackingNumber, nameof(OrderStatus.InTransit), "Yolda", 1, "Anadolu Yıldızı Turizm", "Deniz Aksoy", "Mert Kaplan",
                "İstanbul", "Ankara", departure, 12m, 18m, 13.5m, 18m, 285.50m, 0m, departure.AddHours(-20)),
            new(9002, "OBK2611280002", nameof(OrderStatus.Paid), "Teslim bekleniyor", 1, "Anadolu Yıldızı Turizm", "Elif Yaman", "Can Öztürk",
                "İstanbul", "Bolu", departure.AddHours(6), 5m, 9m, null, null, 148.00m, null, departure.AddHours(-3)),
        ];
    }

    public static ShipmentDetail ShipmentDetail() => new(
        Shipments()[0],
        "+90 555 000 00 01",
        "deniz.aksoy@example.com",
        "+90 555 000 00 02",
        "Kitap kolisi",
        Tracking().Events,
        [new(nameof(PaymentType.Charge), nameof(PaymentStatus.Succeeded), 285.50m, "4242", Departure(Today).AddHours(-20))]);

    public static MeasureResponse Measure(int orderId) => new(orderId, 148.00m, 171.40m, 23.40m, "ExtraCharge");

    public static IReadOnlyList<DailyReportRow> DailyReport()
    {
        var today = Today;
        return
        [
            new(today.AddDays(-2), 41, 11820.50m, 520m, 760m, 310.00m, 95.50m),
            new(today.AddDays(-1), 47, 13455.00m, 610m, 905m, 402.75m, 120.00m),
            new(today, 18, 5120.25m, 232m, 340m, 88.00m, 0m),
        ];
    }

    public static IReadOnlyList<CompanyDto> Companies() =>
    [
        new(1, "Anadolu Yıldızı Turizm", "anadolu-yildizi", "+90 850 000 00 01", true, 4, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)),
        new(2, "Bozkır Ekspres", "bozkir-ekspres", "+90 850 000 00 02", true, 3, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)),
    ];

    public static IReadOnlyList<AdminUserDto> AdminUsers() =>
    [
        new(1, "Site Yöneticisi", "admin@obikargo.test", null, null, [RoleNames.SiteAdmin], true),
        new(2, "Firma Yetkilisi", "firma@obikargo.test", 1, "Anadolu Yıldızı Turizm", [RoleNames.CompanyAdmin], true),
    ];

    public static IReadOnlyList<RoleDto> Roles() =>
    [
        new(1, RoleNames.SiteAdmin, true, [.. Permissions.All.Keys]),
        new(2, RoleNames.CompanyAdmin, false,
        [
            Permissions.TripsView, Permissions.TripsManage, Permissions.BusesManage, Permissions.TariffsManage,
            Permissions.ShipmentsView, Permissions.ShipmentsMeasure, Permissions.ReportsView, Permissions.UsersManage,
            Permissions.TicketsView, Permissions.TicketsManage,
        ]),
        new(3, RoleNames.CompanyStaff, false, [Permissions.TripsView, Permissions.ShipmentsView, Permissions.ShipmentsMeasure]),
    ];

    public static IReadOnlyList<TicketDto> Tickets() =>
    [
        new(1, TicketNumber, nameof(TicketSource.Chat), nameof(TicketStatus.Open), "Deniz Aksoy", "deniz.aksoy@example.com", "+90 555 000 00 01",
            TrackingNumber, 1, "Anadolu Yıldızı Turizm", "Gönderim gecikti", "Tahmini varış saati geçti, bilgi alabilir miyim?",
            null, DateTime.UtcNow.AddHours(-2), null),
    ];
}
