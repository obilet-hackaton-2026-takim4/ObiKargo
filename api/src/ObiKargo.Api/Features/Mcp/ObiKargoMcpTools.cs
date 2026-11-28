using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Features.Search;
using ObiKargo.Api.Features.Tracking;

namespace ObiKargo.Api.Features.Mcp;

/// <summary>
/// The two read-only tools the MCP server offers to external AI assistants (workstream C, C14). They add nothing to
/// the customer funnel: each one calls the service behind the matching public REST endpoint and prints what it
/// returns, in Turkish, as compact JSON. The descriptions are English because they are read by the model.
/// </summary>
/// <remarks>
/// Something the tools cannot look up is <em>returned</em> as a failed tool result, never thrown. An exception would
/// be logged as an error, reach Sentry and carry an English prefix in front of the text the model needs to recover.
/// </remarks>
[McpServerToolType]
public sealed class ObiKargoMcpTools(AppDbContext db, ITripSearchService search, ITrackingService tracking)
{
    /// <summary>Trips per answer: a model reads ten lines comfortably, and a day rarely has more on one route.</summary>
    public const int MaxTrips = 10;

    private const decimal MaxMeasure = 1000m;

    // The description comes from DescriptionAttribute; McpServerToolAttribute has none of its own.
    [McpServerTool(Name = "search_trips", ReadOnly = true, Idempotent = true),
     Description("Search bus trips that can carry a parcel between two Turkish cities on a given day. " +
         "Returns up to 10 trips with their price in TRY and the free luggage capacity. " +
         "Booking and payment happen on https://obikargo.co, not here.")]
    public async Task<CallToolResult> SearchTripsAsync(
        [Description("Departure city by name, e.g. \"İstanbul\". Case and Turkish letters are ignored (\"istanbul\" works).")]
        string fromCity,
        [Description("Arrival city by name, e.g. \"Ankara\".")]
        string toCity,
        [Description("Departure day in Turkey time as YYYY-MM-DD, e.g. 2026-12-01.")]
        string date,
        [Description("Parcel weight in kg (0-1000). Optional: give kg or desi for a real price.")]
        double? kg = null,
        [Description("Parcel volumetric size in desi (0-1000): width x length x height in cm, divided by 3000. Optional.")]
        double? desi = null,
        CancellationToken ct = default)
    {
        var (from, fromError) = await ResolveCityAsync(fromCity, "fromCity", ct);
        if (from is null)
        {
            return Fail(fromError!);
        }

        var (to, toError) = await ResolveCityAsync(toCity, "toCity", ct);
        if (to is null)
        {
            return Fail(toError!);
        }

        if (from.Id == to.Id)
        {
            return Fail("Kalkış ve varış ili aynı olamaz.");
        }

        if (CheckDay(date, out var day) is { } dayError)
        {
            return Fail(dayError);
        }

        if (CheckMeasure(kg, "kg", out var weight) is { } kgError)
        {
            return Fail(kgError);
        }

        if (CheckMeasure(desi, "desi", out var size) is { } desiError)
        {
            return Fail(desiError);
        }

        // The search prices a parcel, so it needs a weight or a size; one kilogram gives a starting price.
        string? note = null;
        if (weight == 0m && size == 0m)
        {
            weight = 1m;
            note = "kg ve desi verilmediği için fiyat 1 kg içindir. Gerçek kg ya da desi ile tekrar arayın.";
        }

        var trips = await search.SearchAsync(
            new TripSearchQuery { FromCityId = from.Id, ToCityId = to.Id, Date = day, Kg = weight, Desi = size },
            ct);

        return Ok(McpJson.Serialize(new
        {
            from = new { id = from.Id, name = from.Name },
            to = new { id = to.Id, name = to.Name },
            date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            kg = weight,
            desi = size,
            note,
            // Tells the model that the day has more to offer than these ten.
            moreTrips = trips.Count > MaxTrips,
            trips = trips.Take(MaxTrips).Select(t => new
            {
                tripId = t.TripId,
                company = t.Company.Name,
                bus = new { brand = t.Bus.Brand, model = t.Bus.Model },
                departureAt = McpJson.TurkeyTime(t.FromStop.DepartureAt!.Value),
                arrivalAt = McpJson.TurkeyTime(t.ToStop.ArrivalAt!.Value),
                durationMinutes = t.DurationMinutes,
                from = Place(t.FromStop),
                to = Place(t.ToStop),
                availableKg = t.AvailableKg,
                price = t.Price,
                currency = t.Currency,
            }).ToList(),
        }));
    }

    [McpServerTool(Name = "track_shipment", ReadOnly = true, Idempotent = true),
     Description("Track an ObiKargo shipment by its tracking number: status, route, cargo and the events so far, " +
         "oldest first. Times are Turkey time (UTC+3).")]
    public async Task<CallToolResult> TrackShipmentAsync(
        [Description("Tracking number of the shipment, e.g. \"OBK2611289001\".")]
        string trackingNumber,
        CancellationToken ct = default)
    {
        var number = trackingNumber.Trim();
        var shipment = number.Length == 0 ? null : await tracking.FindAsync(number, ct);
        if (shipment is null)
        {
            return Fail(number.Length == 0
                ? "Takip numarası gerekli, örneğin OBK2611289001."
                : $"'{number.ToUpperInvariant()}' takip numarasına ait gönderi bulunamadı. " +
                  "Numarayı gönderenin onay e-postasından kontrol edin.");
        }

        return Ok(McpJson.Serialize(new
        {
            trackingNumber = shipment.TrackingNumber,
            status = shipment.Status,
            statusText = shipment.StatusText,
            company = shipment.CompanyName,
            from = Place(shipment.From),
            to = Place(shipment.To),
            estimatedArrivalAt = McpJson.TurkeyTime(shipment.EstimatedArrivalAt),
            cargo = new
            {
                declaredKg = shipment.Cargo.DeclaredKg,
                declaredDesi = shipment.Cargo.DeclaredDesi,
                actualKg = shipment.Cargo.ActualKg,
                actualDesi = shipment.Cargo.ActualDesi,
                priceDifference = shipment.Cargo.PriceDifference,
            },
            events = shipment.Events.Select(e => new
            {
                title = e.Title,
                description = e.Description,
                time = McpJson.TurkeyTime(e.OccurredAt),
                city = e.CityName,
                district = e.DistrictName,
                station = e.StationName,
            }).ToList(),
        }));
    }

    /// <summary>
    /// The one city a name means. Null when the name is unknown or fits several cities; the error then lists what did
    /// match, so that the model can try again with a better name.
    /// </summary>
    private async Task<(CityRef? City, string? Error)> ResolveCityAsync(string name, string parameterName, CancellationToken ct)
    {
        var written = name.Trim();
        var matches = await CityNames.FindAsync(db, written, ct);

        return matches.Count switch
        {
            1 => (matches[0], null),
            0 => (null,
                $"'{written}' adında bir il bulunamadı. {parameterName} ilin tam adı olmalı, örneğin İstanbul, Ankara, İzmir."),
            _ => (null,
                $"'{written}' birden fazla ile eşleşiyor: {string.Join(", ", matches.Select(m => m.Name))}. {parameterName} ilin tam adı olmalı."),
        };
    }

    /// <summary>Null when the day is fine; otherwise the text for the model. The example is tomorrow in Turkey.</summary>
    private static string? CheckDay(string date, out DateOnly day)
    {
        var text = date.Trim();
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
        {
            return null;
        }

        var example = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return $"Tarih geçersiz: '{text}'. Biçim YYYY-MM-DD olmalı (Türkiye'deki kalkış günü), örneğin {example}.";
    }

    /// <summary>Null when the value is fine; otherwise the text for the model. Not given counts as zero.</summary>
    private static string? CheckMeasure(double? value, string name, out decimal measure)
    {
        measure = (decimal)(value ?? 0);
        return measure is >= 0m and <= MaxMeasure ? null : $"{name} 0 ile 1000 arasında olmalı.";
    }

    private static object Place(StopInfo stop) => new
    {
        station = stop.StationName,
        district = stop.DistrictName,
        city = stop.CityName,
    };

    private static CallToolResult Ok(string json) => new()
    {
        Content = [new TextContentBlock { Text = json }],
    };

    /// <summary>A failure the model reads and recovers from, in the words of the product rather than of the SDK.</summary>
    private static CallToolResult Fail(string text) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = text }],
    };
}
