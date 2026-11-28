namespace ObiKargo.Api.Data.Seed;

/// <summary>
/// Static dummy catalogue. Geography (cities, districts) and bus makes/models are real; companies, plates, people and
/// trips are fictional by hackathon rule.
/// </summary>
public static class SeedCatalog
{
    public sealed record StationSeed(string Key, string City, string District, string Name);

    public sealed record BusModelSeed(string Brand, string Model, int SeatCount, decimal LuggageKg, decimal LuggageDesi);

    public sealed record CompanySeed(string Name, string Slug, string Phone, decimal BaseFee, decimal PricePerUnit, decimal PricePerUnitKm);

    /// <param name="StationKey">Key of a <see cref="StationSeed"/>.</param>
    /// <param name="Km">Distance from the first stop.</param>
    /// <param name="Minutes">Driving time from the first stop to arrival at this stop.</param>
    public sealed record RouteStop(string StationKey, int Km, int Minutes);

    public sealed record RouteSeed(string Key, IReadOnlyList<RouteStop> Stops);

    public static readonly IReadOnlyList<StationSeed> Stations =
    [
        new("ist-esenler", "İstanbul", "Bayrampaşa", "Esenler Otogarı"),
        new("ist-harem", "İstanbul", "Üsküdar", "Harem Otogarı"),
        new("koc-gebze", "Kocaeli", "Gebze", "Gebze Otogarı"),
        new("koc-izmit", "Kocaeli", "İzmit", "İzmit Otogarı"),
        new("sak", "Sakarya", "Adapazarı", "Sakarya Otogarı"),
        new("duz", "Düzce", "Merkez", "Düzce Otogarı"),
        new("bol", "Bolu", "Merkez", "Bolu Otogarı"),
        new("ank-asti", "Ankara", "Yenimahalle", "AŞTİ"),
        new("ank-polatli", "Ankara", "Polatlı", "Polatlı Otogarı"),
        new("esk", "Eskişehir", "Tepebaşı", "Eskişehir Otogarı"),
        new("bur", "Bursa", "Osmangazi", "Bursa Terminali"),
        new("bur-inegol", "Bursa", "İnegöl", "İnegöl Otogarı"),
        new("bal", "Balıkesir", "Altıeylül", "Balıkesir Otogarı"),
        new("man-akhisar", "Manisa", "Akhisar", "Akhisar Otogarı"),
        new("man", "Manisa", "Yunusemre", "Manisa Otogarı"),
        new("izm", "İzmir", "Bornova", "İzmir Otogarı"),
        new("ayd", "Aydın", "Efeler", "Aydın Otogarı"),
        new("den", "Denizli", "Pamukkale", "Denizli Otogarı"),
        new("mug", "Muğla", "Menteşe", "Muğla Otogarı"),
        new("mug-bodrum", "Muğla", "Bodrum", "Bodrum Otogarı"),
        new("ant", "Antalya", "Kepez", "Antalya Otogarı"),
        new("ant-manavgat", "Antalya", "Manavgat", "Manavgat Otogarı"),
        new("ant-alanya", "Antalya", "Alanya", "Alanya Otogarı"),
        new("brd", "Burdur", "Merkez", "Burdur Otogarı"),
        new("isp", "Isparta", "Merkez", "Isparta Otogarı"),
        new("afy", "Afyonkarahisar", "Merkez", "Afyonkarahisar Otogarı"),
        new("kut", "Kütahya", "Merkez", "Kütahya Otogarı"),
        new("usk", "Uşak", "Merkez", "Uşak Otogarı"),
        new("kon", "Konya", "Selçuklu", "Konya Otogarı"),
        new("aks", "Aksaray", "Merkez", "Aksaray Otogarı"),
        new("nev", "Nevşehir", "Merkez", "Nevşehir Otogarı"),
        new("kay", "Kayseri", "Kocasinan", "Kayseri Otogarı"),
        new("ada", "Adana", "Seyhan", "Adana Otogarı"),
        new("mer-tarsus", "Mersin", "Tarsus", "Tarsus Otogarı"),
        new("mer", "Mersin", "Akdeniz", "Mersin Otogarı"),
        new("kkl", "Kırıkkale", "Merkez", "Kırıkkale Otogarı"),
        new("cor", "Çorum", "Merkez", "Çorum Otogarı"),
        new("sam", "Samsun", "İlkadım", "Samsun Otogarı"),
        new("ord", "Ordu", "Altınordu", "Ordu Otogarı"),
        new("gir", "Giresun", "Merkez", "Giresun Otogarı"),
        new("tra", "Trabzon", "Ortahisar", "Trabzon Otogarı"),
        new("tek-corlu", "Tekirdağ", "Çorlu", "Çorlu Otogarı"),
        new("krk-luleburgaz", "Kırklareli", "Lüleburgaz", "Lüleburgaz Otogarı"),
        new("edi", "Edirne", "Merkez", "Edirne Otogarı"),
    ];

    public static readonly IReadOnlyList<BusModelSeed> BusModels =
    [
        new("Mercedes-Benz", "Travego 16", 46, 2400m, 3300m),
        new("Mercedes-Benz", "Tourismo 15", 46, 2200m, 3000m),
        new("MAN", "Lion's Coach", 50, 2500m, 3500m),
        new("Setra", "S 517 HD", 54, 2800m, 4000m),
        new("Setra", "S 516 HD", 50, 2600m, 3700m),
    ];

    public static readonly IReadOnlyList<CompanySeed> Companies =
    [
        new("Anadolu Yıldızı Turizm", "anadolu-yildizi", "+90 850 000 00 01", 60m, 4.50m, 0.0120m),
        new("Bozkır Ekspres", "bozkir-ekspres", "+90 850 000 00 02", 55m, 4.80m, 0.0110m),
        new("Mavi Rota Seyahat", "mavi-rota", "+90 850 000 00 03", 70m, 4.20m, 0.0130m),
        new("Kuzey Hattı Turizm", "kuzey-hatti", "+90 850 000 00 04", 50m, 5.00m, 0.0100m),
        new("Ege Rüzgarı Seyahat", "ege-ruzgari", "+90 850 000 00 05", 65m, 4.40m, 0.0125m),
        new("Toros Yolu Turizm", "toros-yolu", "+90 850 000 00 06", 58m, 4.60m, 0.0115m),
        new("Başkent Hattı Turizm", "baskent-hatti", "+90 850 000 00 07", 62m, 4.30m, 0.0120m),
        new("Marmara Kervan Seyahat", "marmara-kervan", "+90 850 000 00 08", 52m, 4.90m, 0.0105m),
        new("Güney Işığı Turizm", "guney-isigi", "+90 850 000 00 09", 68m, 4.10m, 0.0135m),
        new("Yeşil Vadi Seyahat", "yesil-vadi", "+90 850 000 00 10", 57m, 4.70m, 0.0110m),
    ];

    public static readonly IReadOnlyList<RouteSeed> Routes =
    [
        new("ist-ank", [new("ist-esenler", 0, 0), new("koc-izmit", 110, 95), new("sak", 150, 130), new("duz", 215, 180), new("bol", 260, 225), new("ank-asti", 450, 375)]),
        new("ist-izm", [new("ist-esenler", 0, 0), new("bur", 155, 150), new("bal", 300, 270), new("man-akhisar", 385, 340), new("man", 435, 385), new("izm", 475, 425)]),
        new("ist-ant", [new("ist-harem", 0, 0), new("koc-gebze", 50, 45), new("koc-izmit", 100, 85), new("kut", 330, 300), new("afy", 430, 385), new("brd", 600, 520), new("ant", 720, 630)]),
        new("ank-izm", [new("ank-asti", 0, 0), new("ank-polatli", 78, 60), new("afy", 256, 205), new("usk", 370, 300), new("man", 545, 440), new("izm", 580, 480)]),
        new("ank-ant", [new("ank-asti", 0, 0), new("afy", 256, 200), new("isp", 420, 345), new("ant", 545, 470)]),
        new("ank-mer", [new("ank-asti", 0, 0), new("aks", 225, 170), new("ada", 490, 370), new("mer-tarsus", 530, 405), new("mer", 560, 435)]),
        new("ank-kay", [new("ank-asti", 0, 0), new("kkl", 75, 60), new("nev", 280, 220), new("kay", 360, 290)]),
        new("ank-tra", [new("ank-asti", 0, 0), new("kkl", 75, 60), new("cor", 245, 185), new("sam", 415, 320), new("ord", 570, 440), new("gir", 615, 480), new("tra", 745, 590)]),
        new("ist-edi", [new("ist-esenler", 0, 0), new("tek-corlu", 110, 90), new("krk-luleburgaz", 160, 130), new("edi", 235, 185)]),
        new("izm-ant", [new("izm", 0, 0), new("ayd", 125, 100), new("den", 250, 200), new("brd", 400, 330), new("ant", 520, 430)]),
        new("izm-bod", [new("izm", 0, 0), new("ayd", 125, 100), new("mug", 225, 190), new("mug-bodrum", 330, 280)]),
        new("ant-ank", [new("ant-alanya", 0, 0), new("ant-manavgat", 60, 55), new("ant", 135, 120), new("kon", 440, 400), new("ank-asti", 700, 590)]),
        new("bur-ank", [new("bur", 0, 0), new("bur-inegol", 45, 40), new("esk", 150, 125), new("ank-polatli", 305, 240), new("ank-asti", 385, 300)]),
    ];

    /// <summary>Local departure times a seeded trip can start at.</summary>
    public static readonly IReadOnlyList<TimeOnly> DepartureSlots =
    [
        new(6, 30), new(8, 0), new(9, 30), new(11, 0), new(13, 0), new(15, 30), new(18, 0), new(20, 30), new(22, 30), new(23, 45),
    ];

    /// <summary>Minutes a bus waits at an intermediate stop.</summary>
    public const int DwellMinutes = 10;

    /// <summary>How many days ahead trips are kept available.</summary>
    public const int TripHorizonDays = 14;
}
