using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The MCP endpoint for external AI assistants (C14), spoken to as JSON-RPC over HTTP so no MCP client package is
/// needed here. Own fixture because one test books an order.
/// </summary>
public class McpEndpointTests(McpEndpointTests.Fixture fixture) : IClassFixture<McpEndpointTests.Fixture>
{
    public sealed class Fixture : IAsyncLifetime
    {
        public ApiFactory Factory { get; } = new();
        public Task InitializeAsync() => Factory.InitializeAsync();
        public Task DisposeAsync() => Factory.DisposeAsync();
    }

    private static readonly DateOnly Tomorrow = IstanbulTime.LocalDate(DateTime.UtcNow).AddDays(1);

    private RawMcpClient Client() => new(fixture.Factory.CreateClient());

    private static object InitializeParameters() => new
    {
        protocolVersion = "2025-06-18",
        capabilities = new { },
        clientInfo = new { name = "tests", version = "1.0" },
    };

    /// <summary>Tool arguments as a model sends them: keys it left out are not in the JSON at all.</summary>
    private static Dictionary<string, object> Arguments(params (string Key, object? Value)[] entries) =>
        entries.Where(e => e.Value is not null).ToDictionary(e => e.Key, e => e.Value!);

    private static Task<JsonElement> CallToolAsync(
        RawMcpClient client, string tool, params (string Key, object? Value)[] arguments) =>
        client.CallAsync("tools/call", new { name = tool, arguments = Arguments(arguments) });

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>The one text block a tool answers with.</summary>
    private static string ToolText(JsonElement toolResult)
    {
        var content = toolResult.GetProperty("content").EnumerateArray().ToList();
        return Assert.Single(content).GetProperty("text").GetString()!;
    }

    /// <summary>The tool's JSON for a successful call.</summary>
    private static JsonElement ToolData(JsonElement toolResult)
    {
        // A successful result leaves isError out, or sets it to false.
        Assert.True(!toolResult.TryGetProperty("isError", out var isError) || !isError.GetBoolean(), toolResult.GetRawText());
        return JsonDocument.Parse(ToolText(toolResult)).RootElement.Clone();
    }

    /// <summary>The text of a failed call, which the model reads to correct itself.</summary>
    private static string ToolErrorText(JsonElement toolResult)
    {
        Assert.True(toolResult.GetProperty("isError").GetBoolean(), toolResult.GetRawText());
        return ToolText(toolResult);
    }

    private static bool Has(JsonElement element, string property) => element.TryGetProperty(property, out _);

    /// <summary>A schema's <c>type</c>: one name, or a list of names such as <c>["number","null"]</c>.</summary>
    private static List<string> SchemaTypes(JsonElement property)
    {
        var type = property.GetProperty("type");
        return type.ValueKind == JsonValueKind.Array
            ? type.EnumerateArray().Select(t => t.GetString()!).ToList()
            : [type.GetString()!];
    }

    /// <summary>What the tool must print for an instant: Turkey time, with the offset spelled out.</summary>
    private static string TurkeyTime(DateTime utc) =>
        utc.Add(IstanbulTime.Offset).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture) + "+03:00";

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = await action(db);
        await db.SaveChangesAsync();
        return result;
    }

    private Task<int> CityIdAsync(string name) =>
        WithDbAsync(db => db.Cities.Where(c => c.Name == name).Select(c => c.Id).SingleAsync());

    private Task<List<TripSearchResult>> RestSearchAsync(int fromId, int toId, DateOnly day, decimal kg, decimal desi) =>
        fixture.Factory.CreateClient().GetFromJsonAsync<List<TripSearchResult>>(
            FormattableString.Invariant($"/api/public/trips/search?fromCityId={fromId}&toCityId={toId}&date={Day(day)}&kg={kg}&desi={desi}"))!;

    [Fact]
    public async Task Initialize_answers_with_a_protocol_version_and_server_info()
    {
        var initialize = await Client().CallAsync("initialize", InitializeParameters());

        // The version is negotiated, so it follows the SDK; it must be one the protocol knows.
        Assert.InRange(initialize.GetProperty("protocolVersion").GetString()!, "2024-11-05", "2026-12-31");
        Assert.Equal("obikargo", initialize.GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.Equal("1.0.0", initialize.GetProperty("serverInfo").GetProperty("version").GetString());
        Assert.Equal(JsonValueKind.Object, initialize.GetProperty("capabilities").GetProperty("tools").ValueKind);
    }

    [Fact]
    public async Task Tools_list_shows_both_read_only_tools_with_their_input_schema()
    {
        var client = Client();
        client.ProtocolVersion = (await client.CallAsync("initialize", InitializeParameters()))
            .GetProperty("protocolVersion").GetString();

        var tools = (await client.CallAsync("tools/list")).GetProperty("tools").EnumerateArray().ToList();

        Assert.Equal(["search_trips", "track_shipment"], tools.Select(t => t.GetProperty("name").GetString()).Order());
        var search = tools.Single(t => t.GetProperty("name").GetString() == "search_trips");
        var track = tools.Single(t => t.GetProperty("name").GetString() == "track_shipment");

        Assert.Equal(
            "Search bus trips that can carry a parcel between two Turkish cities on a given day. " +
            "Returns up to 10 trips with their price in TRY and the free luggage capacity. " +
            "Booking and payment happen on https://obikargo.co, not here.",
            search.GetProperty("description").GetString());
        var schema = search.GetProperty("inputSchema");
        Assert.Equal("object", schema.GetProperty("type").GetString());
        var properties = schema.GetProperty("properties");
        Assert.Equal(["date", "desi", "fromCity", "kg", "toCity"],
            properties.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.All(["fromCity", "toCity", "date"], name => Assert.Equal(["string"], SchemaTypes(properties.GetProperty(name))));
        Assert.All(["kg", "desi"], name => Assert.Equal(["number", "null"], SchemaTypes(properties.GetProperty(name))));
        Assert.Equal(["date", "fromCity", "toCity"],
            schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()).Order(StringComparer.Ordinal));
        // Both tools only read, and the server tells the client so.
        Assert.True(search.GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean());
        Assert.True(track.GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean());

        Assert.Equal("Track an ObiKargo shipment by its tracking number: status, route, cargo and the events so far, " +
            "oldest first. Times are Turkey time (UTC+3).", track.GetProperty("description").GetString());
        var trackSchema = track.GetProperty("inputSchema");
        Assert.Equal(["trackingNumber"], trackSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name));
        Assert.Equal(["string"], SchemaTypes(trackSchema.GetProperty("properties").GetProperty("trackingNumber")));
        Assert.Equal(["trackingNumber"], trackSchema.GetProperty("required").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Search_trips_resolves_city_names_and_returns_what_the_rest_search_returns()
    {
        // A model types city names the way it likes: lower case, without the dotted capital İ.
        var searchResult = await CallToolAsync(Client(), "search_trips",
            ("fromCity", "istanbul"), ("toCity", "ANKARA"), ("date", Day(Tomorrow)), ("kg", 10), ("desi", 12));

        // The model reads this text as it is: short, with Turkish letters and the offset kept as characters.
        var text = ToolText(searchResult);
        Assert.Contains("\"from\":{\"id\":", text);
        Assert.DoesNotContain("\\u", text);
        Assert.Contains("\"departureAt\":\"", text);
        Assert.Contains("+03:00\"", text);

        var result = ToolData(searchResult);

        Assert.Equal("İstanbul", result.GetProperty("from").GetProperty("name").GetString());
        Assert.Equal("Ankara", result.GetProperty("to").GetProperty("name").GetString());
        Assert.Equal(Day(Tomorrow), result.GetProperty("date").GetString());

        var trips = result.GetProperty("trips").EnumerateArray().ToList();
        Assert.NotEmpty(trips);

        // The same trips, in the same order, as GET /api/public/trips/search gives for the same parcel.
        var (istanbulId, ankaraId) = (await CityIdAsync("İstanbul"), await CityIdAsync("Ankara"));
        Assert.Equal(istanbulId, result.GetProperty("from").GetProperty("id").GetInt32());
        Assert.Equal(ankaraId, result.GetProperty("to").GetProperty("id").GetInt32());
        var rest = await RestSearchAsync(istanbulId, ankaraId, Tomorrow, 10m, 12m);
        Assert.Equal(rest.Select(r => r.TripId), trips.Select(t => t.GetProperty("tripId").GetInt32()));

        var trip = trips[0];
        var expected = rest[0];
        Assert.Equal(expected.Company.Name, trip.GetProperty("company").GetString());
        Assert.Equal(expected.Bus.Brand, trip.GetProperty("bus").GetProperty("brand").GetString());
        Assert.Equal(expected.Bus.Model, trip.GetProperty("bus").GetProperty("model").GetString());
        Assert.Equal(TurkeyTime(expected.FromStop.DepartureAt!.Value), trip.GetProperty("departureAt").GetString());
        Assert.Equal(TurkeyTime(expected.ToStop.ArrivalAt!.Value), trip.GetProperty("arrivalAt").GetString());
        Assert.Equal(expected.DurationMinutes, trip.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(expected.FromStop.StationName, trip.GetProperty("from").GetProperty("station").GetString());
        Assert.Equal(expected.FromStop.DistrictName, trip.GetProperty("from").GetProperty("district").GetString());
        Assert.Equal(expected.FromStop.CityName, trip.GetProperty("from").GetProperty("city").GetString());
        Assert.Equal(expected.ToStop.StationName, trip.GetProperty("to").GetProperty("station").GetString());
        Assert.Equal(expected.ToStop.DistrictName, trip.GetProperty("to").GetProperty("district").GetString());
        Assert.Equal(expected.ToStop.CityName, trip.GetProperty("to").GetProperty("city").GetString());
        Assert.Equal(expected.AvailableKg, trip.GetProperty("availableKg").GetDecimal());
        Assert.Equal(expected.Price, trip.GetProperty("price").GetDecimal());
        Assert.True(expected.Price > 0m);
        Assert.Equal(expected.Currency, trip.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Search_trips_without_a_weight_searches_one_kg_and_says_so()
    {
        var client = Client();

        var omitted = ToolData(await CallToolAsync(client, "search_trips",
            ("fromCity", "İstanbul"), ("toCity", "Ankara"), ("date", Day(Tomorrow))));
        var zero = ToolData(await CallToolAsync(client, "search_trips",
            ("fromCity", "İstanbul"), ("toCity", "Ankara"), ("date", Day(Tomorrow)), ("kg", 0), ("desi", 0)));

        foreach (var result in new[] { omitted, zero })
        {
            Assert.Equal(1m, result.GetProperty("kg").GetDecimal());
            Assert.Equal(0m, result.GetProperty("desi").GetDecimal());
            Assert.Contains("1 kg", result.GetProperty("note").GetString());
        }

        // One kilogram costs exactly what the REST search charges for one kilogram.
        var (istanbulId, ankaraId) = (await CityIdAsync("İstanbul"), await CityIdAsync("Ankara"));
        var rest = await RestSearchAsync(istanbulId, ankaraId, Tomorrow, 1m, 0m);
        Assert.Equal(rest[0].Price, omitted.GetProperty("trips")[0].GetProperty("price").GetDecimal());

        // A weight or size of its own needs no note.
        var given = ToolData(await CallToolAsync(client, "search_trips",
            ("fromCity", "İstanbul"), ("toCity", "Ankara"), ("date", Day(Tomorrow)), ("kg", 5.5)));
        Assert.Equal(5.5m, given.GetProperty("kg").GetDecimal());
        Assert.False(Has(given, "note"), given.GetRawText());
    }

    [Fact]
    public async Task Search_trips_returns_at_most_ten_trips()
    {
        var result = ToolData(await CallToolAsync(Client(), "search_trips",
            ("fromCity", "İstanbul"), ("toCity", "Ankara"), ("date", Day(Tomorrow)), ("kg", 1)));

        // What the REST search lists for the same parcel: the tool shows its first ten and says whether it cut.
        var (istanbulId, ankaraId) = (await CityIdAsync("İstanbul"), await CityIdAsync("Ankara"));
        var rest = await RestSearchAsync(istanbulId, ankaraId, Tomorrow, 1m, 0m);

        Assert.Equal(Math.Min(rest.Count, 10), result.GetProperty("trips").GetArrayLength());
        Assert.Equal(rest.Count > 10, result.GetProperty("moreTrips").GetBoolean());
    }

    [Fact]
    public async Task Search_trips_rejects_an_unknown_an_ambiguous_or_same_city_and_a_bad_date()
    {
        var client = Client();

        var unknown = ToolErrorText(await CallToolAsync(client, "search_trips",
            ("fromCity", "Atlantis"), ("toCity", "Ankara"), ("date", Day(Tomorrow))));
        Assert.Contains("Atlantis", unknown);
        Assert.Contains("bulunamadı", unknown);

        // A second city whose name differs from a real one only in case: the name alone no longer picks one.
        // Bolu is used by no other test, so the extra row cannot disturb them.
        await WithDbAsync(db =>
        {
            db.Cities.Add(new City { PlateCode = 900, Name = "BOLU" });
            return Task.FromResult(0);
        });
        var ambiguous = ToolErrorText(await CallToolAsync(client, "search_trips",
            ("fromCity", "bolu"), ("toCity", "Ankara"), ("date", Day(Tomorrow))));
        Assert.Contains("Bolu", ambiguous);
        Assert.Contains("BOLU", ambiguous);

        // Written exactly as it is stored, the name still means that one city.
        var exact = ToolData(await CallToolAsync(client, "search_trips",
            ("fromCity", "Bolu"), ("toCity", "Ankara"), ("date", Day(Tomorrow))));
        Assert.Equal("Bolu", exact.GetProperty("from").GetProperty("name").GetString());

        var same = ToolErrorText(await CallToolAsync(client, "search_trips",
            ("fromCity", "İzmir"), ("toCity", "IZMIR"), ("date", Day(Tomorrow))));
        Assert.Equal("Kalkış ve varış ili aynı olamaz.", same);

        var badDate = ToolErrorText(await CallToolAsync(client, "search_trips",
            ("fromCity", "İstanbul"), ("toCity", "Ankara"), ("date", "29.11.2026")));
        Assert.Contains("YYYY-MM-DD", badDate);

        var negative = ToolErrorText(await CallToolAsync(client, "search_trips",
            ("fromCity", "İstanbul"), ("toCity", "Ankara"), ("date", Day(Tomorrow)), ("kg", -5)));
        Assert.Contains("kg", negative);

        // A required argument left out is the SDK's to report, in its own words. What matters here is the shape:
        // a tool error on HTTP 200, the same as the ones above.
        ToolErrorText(await CallToolAsync(client, "search_trips", ("fromCity", "İstanbul"), ("date", Day(Tomorrow))));
    }

    [Fact]
    public async Task Search_trips_for_a_day_without_trips_returns_an_empty_list()
    {
        var result = ToolData(await CallToolAsync(Client(), "search_trips",
            ("fromCity", "İstanbul"), ("toCity", "Ankara"), ("date", Day(Tomorrow.AddYears(2)))));

        Assert.Empty(result.GetProperty("trips").EnumerateArray());
        Assert.False(result.GetProperty("moreTrips").GetBoolean());
    }

    [Fact]
    public async Task Track_shipment_returns_the_order_booked_in_this_test()
    {
        var (confirmation, trip, createdAtUtc) = await BookOrderAsync();

        // The lookup ignores case, like the REST endpoint does.
        var result = ToolData(await CallToolAsync(Client(), "track_shipment",
            ("trackingNumber", confirmation.TrackingNumber.ToLowerInvariant())));

        Assert.Equal(confirmation.TrackingNumber, result.GetProperty("trackingNumber").GetString());
        Assert.Equal(nameof(OrderStatus.Paid), result.GetProperty("status").GetString());
        Assert.Equal("Teslim bekleniyor", result.GetProperty("statusText").GetString());
        Assert.Equal(trip.Company.Name, result.GetProperty("company").GetString());

        Assert.Equal(trip.FromStop.StationName, result.GetProperty("from").GetProperty("station").GetString());
        Assert.Equal(trip.FromStop.DistrictName, result.GetProperty("from").GetProperty("district").GetString());
        Assert.Equal(trip.FromStop.CityName, result.GetProperty("from").GetProperty("city").GetString());
        Assert.Equal(trip.ToStop.StationName, result.GetProperty("to").GetProperty("station").GetString());
        Assert.Equal(trip.ToStop.CityName, result.GetProperty("to").GetProperty("city").GetString());
        Assert.Equal(TurkeyTime(trip.ToStop.ArrivalAt!.Value), result.GetProperty("estimatedArrivalAt").GetString());

        // Not measured yet, so there is no actual weight and no price difference to report.
        var cargo = result.GetProperty("cargo");
        Assert.Equal(3m, cargo.GetProperty("declaredKg").GetDecimal());
        Assert.Equal(4m, cargo.GetProperty("declaredDesi").GetDecimal());
        Assert.False(Has(cargo, "actualKg"), cargo.GetRawText());
        Assert.False(Has(cargo, "priceDifference"), cargo.GetRawText());

        var created = Assert.Single(result.GetProperty("events").EnumerateArray());
        Assert.Equal("Sipariş oluşturuldu", created.GetProperty("title").GetString());
        Assert.Equal(TurkeyTime(createdAtUtc), created.GetProperty("time").GetString());
    }

    [Fact]
    public async Task Track_shipment_reports_an_unknown_number_as_a_tool_error()
    {
        // CallAsync insists on HTTP 200: the failure must not surface as an HTTP error.
        var text = ToolErrorText(await CallToolAsync(Client(), "track_shipment", ("trackingNumber", "OBK0000000001")));

        Assert.Contains("bulunamadı", text);
        Assert.Contains("OBK0000000001", text);
    }

    /// <summary>Books a real order through the public API, the way a customer does.</summary>
    private async Task<(OrderConfirmation Confirmation, TripSearchResult Trip, DateTime CreatedAtUtc)> BookOrderAsync()
    {
        const decimal kg = 3m, desi = 4m;
        var (istanbulId, ankaraId) = (await CityIdAsync("İstanbul"), await CityIdAsync("Ankara"));
        var trip = (await RestSearchAsync(istanbulId, ankaraId, Tomorrow.AddDays(3), kg, desi))[0];

        var response = await fixture.Factory.CreateClient().PostAsJsonAsync("/api/public/orders", new
        {
            tripId = trip.TripId,
            fromStopId = trip.FromStop.StopId,
            toStopId = trip.ToStop.StopId,
            cargo = new { kg, desi, description = "Koli" },
            sender = new { fullName = "Elif Yaman", phone = "5550000011", email = "elif@example.com" },
            receiver = new { fullName = "Can Öztürk", phone = "5550000012" },
            payment = new { cardHolder = "Elif Yaman", cardNumber = "4242424242424242", expiry = "12/29", cvv = "123" },
            acceptances = new { kvkk = true, distanceSales = true, cargoTerms = true, measurementDifference = true },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = (await response.Content.ReadFromJsonAsync<OrderConfirmation>())!;

        var createdAtUtc = await WithDbAsync(db => db.ShipmentEvents.AsNoTracking()
            .Where(e => e.OrderId == confirmation.OrderId)
            .Select(e => e.OccurredAt).SingleAsync());
        return (confirmation, trip, createdAtUtc);
    }
}

/// <summary>
/// The MCP endpoint is public, so it has to count against the general per-client budget like every other path.
/// A fresh host keeps the one-minute window to this test.
/// </summary>
public class McpRateLimitTests : IAsyncLifetime
{
    private ApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory
        {
            ExtraWebHostSetup = builder =>
            {
                builder.UseSetting("RateLimit:Enabled", "true");
                builder.UseSetting("RateLimit:GeneralPerMinute", "4");
            },
        };
        await _factory.InitializeAsync();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Mcp_requests_count_against_the_general_cap()
    {
        var client = new RawMcpClient(_factory.CreateClient());

        for (var request = 1; request <= 4; request++)
        {
            Assert.Equal(2, (await client.CallAsync("tools/list")).GetProperty("tools").GetArrayLength());
        }

        var (fifth, body, _) = await client.SendAsync("tools/list", null);
        using (fifth)
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, fifth.StatusCode);
            Assert.Equal("application/problem+json", fifth.Content.Headers.ContentType?.MediaType);
        }

        using var problem = JsonDocument.Parse(body);
        Assert.Equal("Çok fazla istek", problem.RootElement.GetProperty("title").GetString());
    }
}

/// <summary>
/// The smallest MCP client, shared by the two test classes. The server answers a request with plain JSON or with an
/// SSE stream that carries one JSON message per <c>data:</c> line, so both are read; a session id handed out by
/// <c>initialize</c> goes back on every later request, as does the negotiated protocol version.
/// </summary>
internal sealed class RawMcpClient(HttpClient http)
{
    public const string Endpoint = "/api/public/mcp";

    private int _nextId;

    public string? SessionId { get; private set; }

    public string? ProtocolVersion { get; set; }

    /// <summary>
    /// One JSON-RPC request as a POST. The response is handed over unread apart from its body, so the caller decides
    /// what a status other than 200 means.
    /// </summary>
    public async Task<(HttpResponseMessage Response, string Body, int RequestId)> SendAsync(string method, object? parameters)
    {
        var id = Interlocked.Increment(ref _nextId);
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id, method, @params = parameters }),
        };
        // The server insists on both: it answers 406 to a client that accepts only one of them.
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        if (ProtocolVersion is not null)
        {
            request.Headers.Add("MCP-Protocol-Version", ProtocolVersion);
        }

        if (SessionId is not null)
        {
            request.Headers.Add("Mcp-Session-Id", SessionId);
        }

        var response = await http.SendAsync(request);
        if (response.Headers.TryGetValues("Mcp-Session-Id", out var sessions))
        {
            SessionId = sessions.Single();
        }

        return (response, await response.Content.ReadAsStringAsync(), id);
    }

    /// <summary>The <c>result</c> of the JSON-RPC response. A protocol-level <c>error</c> fails the test.</summary>
    public async Task<JsonElement> CallAsync(string method, object? parameters = null)
    {
        var (response, body, id) = await SendAsync(method, parameters);
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        using (response)
        {
            Assert.True(HttpStatusCode.OK == response.StatusCode,
                $"{method} came back as {(int)response.StatusCode} instead of 200: {body}");
        }

        var messages = mediaType == "text/event-stream" ? ReadEventStream(body) : [JsonDocument.Parse(body).RootElement.Clone()];
        var message = messages.Single(m => m.TryGetProperty("id", out var messageId) && messageId.GetInt64() == id);
        // Printed with ToString(): an absent error has no raw text to give.
        Assert.True(!message.TryGetProperty("error", out var error), $"{method} answered with a protocol error: {error}");
        return message.GetProperty("result").Clone();
    }

    private static List<JsonElement> ReadEventStream(string body) =>
        body.Split('\n')
            .Where(line => line.StartsWith("data:", StringComparison.Ordinal))
            .Select(line => JsonDocument.Parse(line["data:".Length..].Trim()).RootElement.Clone())
            .ToList();
}
