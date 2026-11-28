using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>
/// Data and checks the booking tests share between the two engines: the in-memory SQLite database every test uses
/// and the opt-in SQL Server one.
/// </summary>
internal static class BookingTestHelpers
{
    public const decimal ParcelKg = 5m;
    public const decimal ParcelDesi = 5m;

    /// <summary>
    /// The first <paramref name="count"/> trips, by departure time, that leave at the earliest tomorrow, have at least
    /// four stops, carry no order yet and have room for a <see cref="ParcelKg"/> kg / <see cref="ParcelDesi"/> desi
    /// parcel from stop 1 to stop 3 (segments 1 and 2), measured with the real <see cref="CapacityCalculator"/>.
    /// </summary>
    public static async Task<List<TripJourney>> FreshJourneysAsync(AppDbContext db, CapacityOptions options, int count)
    {
        var earliestDeparture = DateTime.UtcNow.AddDays(1);
        var trips = await db.Trips.AsNoTracking()
            .Include(t => t.Stops)
            .Include(t => t.Segments)
            .Include(t => t.Bus).ThenInclude(b => b.BusModel)
            .AsSplitQuery()
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > earliestDeparture
                && t.Stops.Count >= 4
                && !db.Orders.Any(o => o.TripId == t.Id))
            .OrderBy(t => t.DepartureAt)
            .ThenBy(t => t.Id)
            .ToListAsync();

        var journeys = trips
            .Select(t => TripJourney.Create(t, t.Stops.Single(s => s.Sequence == 1), t.Stops.Single(s => s.Sequence == 3))!)
            .Where(j => j.FreeCapacity(options).CanFit(ParcelKg, ParcelDesi))
            .Take(count)
            .ToList();

        Assert.True(journeys.Count == count,
            $"The seed has only {journeys.Count} fresh trips with room for a {ParcelKg} kg / {ParcelDesi} desi parcel; {count} are needed.");
        return journeys;
    }

    public static BookingRequest Request(TripJourney journey, string senderName) => new(
        journey.Trip.Id, journey.From.Id, journey.To.Id, ParcelKg, ParcelDesi, "Test kolisi",
        senderName, "5550000001", "gonderen@example.com", "Test Alıcı", "5550000002", CardLast4: "4242");

    /// <summary>An order row written directly: what a booking that has already committed leaves behind.</summary>
    public static async Task AddOrderAsync(AppDbContext db, TripJourney journey, string trackingNumber)
    {
        db.Orders.Add(new Order
        {
            TrackingNumber = trackingNumber,
            Customer = new Customer { FullName = "Diğer Gönderen", Phone = "+90 555 000 00 00", Email = "diger@example.com" },
            CompanyId = journey.Trip.CompanyId,
            TripId = journey.Trip.Id,
            FromStopId = journey.From.Id,
            ToStopId = journey.To.Id,
            Status = OrderStatus.Paid,
            ReceiverFullName = "Diğer Alıcı",
            ReceiverPhone = "+90 555 000 00 01",
            Cargo = new Cargo { DeclaredKg = ParcelKg, DeclaredDesi = ParcelDesi },
        });
        await db.SaveChangesAsync();
    }

    /// <summary>Cargo booked on every segment of the trip, by stop sequence.</summary>
    public static Task<Dictionary<int, (decimal Kg, decimal Desi)>> LoadsAsync(AppDbContext db, int tripId) =>
        db.TripSegments.AsNoTracking()
            .Where(s => s.TripId == tripId)
            .ToDictionaryAsync(s => s.Sequence, s => (s.CargoKg, s.CargoDesi));

    public static Task<List<string>> TrackingNumbersAsync(AppDbContext db, int tripId) =>
        db.Orders.AsNoTracking()
            .Where(o => o.TripId == tripId)
            .OrderBy(o => o.Id)
            .Select(o => o.TrackingNumber)
            .ToListAsync();

    /// <summary>Exactly one parcel more on the journey's segments, and nothing anywhere else on the trip.</summary>
    public static void AssertOneParcelMore(
        TripJourney journey,
        Dictionary<int, (decimal Kg, decimal Desi)> before,
        Dictionary<int, (decimal Kg, decimal Desi)> after,
        string context)
    {
        Assert.True(before.Keys.ToHashSet().SetEquals(after.Keys), $"{context}: the trip's segments changed.");

        var journeySegments = journey.Segments.Select(s => s.Sequence).ToHashSet();
        foreach (var (sequence, load) in after)
        {
            var previous = before[sequence];
            (decimal Kg, decimal Desi) expected = journeySegments.Contains(sequence)
                ? (previous.Kg + ParcelKg, previous.Desi + ParcelDesi)
                : previous;
            Assert.True(load == expected,
                $"{context}: segment {sequence} holds {load.Kg} kg / {load.Desi} desi, expected {expected.Kg} kg / {expected.Desi} desi.");
        }
    }

    /// <summary>
    /// Books a parcel whose tracking number is taken by another booking between the pre-check and the insert. The
    /// booking must come back with a new number and write exactly one parcel.
    /// </summary>
    /// <param name="rootServices">
    /// Services of a test host whose context options carry the <paramref name="collision"/>.
    /// </param>
    public static async Task AssertTakenNumberIsRetriedAsync(IServiceProvider rootServices, TrackingNumberCollision collision)
    {
        await using var scope = rootServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<CapacityOptions>>().Value;
        var journey = (await FreshJourneysAsync(db, options, 1))[0];

        // The other booking committed after this one's pre-check: the number is taken, but only the index knows.
        var taken = await FreeTrackingNumberAsync(db);
        await AddOrderAsync(db, journey, taken);
        var before = await LoadsAsync(db, journey.Trip.Id);
        collision.Arm(db, taken);

        var result = await scope.ServiceProvider.GetRequiredService<IOrderBookingService>()
            .BookAsync(Request(journey, "Geç Gelen Gönderen"));

        Assert.True(collision.Fired, "The duplicate never reached the database.");
        Assert.True(result.Succeeded, $"The booking failed with {result.Error} instead of retrying with a new tracking number.");
        Assert.NotEqual(taken, result.Confirmation!.TrackingNumber);
        AssertOneParcelMore(journey, before, await LoadsAsync(db, journey.Trip.Id), "After the retry");
        Assert.Equal(
            [taken, result.Confirmation.TrackingNumber],
            await TrackingNumbersAsync(db, journey.Trip.Id));
    }

    /// <summary>
    /// A number of today that no order uses, so the test also works on a database that is kept between runs.
    /// </summary>
    private static async Task<string> FreeTrackingNumberAsync(AppDbContext db)
    {
        while (true)
        {
            var candidate = TrackingNumberGenerator.Create(DateTime.UtcNow, Random.Shared.Next(10_000));
            if (!await db.Orders.AnyAsync(o => o.TrackingNumber == candidate))
            {
                return candidate;
            }
        }
    }
}
