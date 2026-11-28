using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Orders;
using ObiKargo.Api.Features.Search;
using ObiKargo.Api.Features.Simulation;

namespace ObiKargo.Api.Tests;

/// <summary>Gaps found while auditing the live site on 2026-11-28.</summary>
public class BackendGapTests : IAsyncLifetime
{
    private sealed record Trip(int Id, int CompanyId, int BusId, int FromStopId, int ToStopId);

    private ApiFactory _factory = null!;
    private readonly HashSet<int> _invalidatedTrips = [];

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory
        {
            ExtraWebHostSetup = builder => builder.ConfigureServices(services =>
            {
                // Search cache: keep the real one and note every invalidation.
                var cache = services.Last(d => d.ServiceType == typeof(ISearchCache));
                services.Remove(cache);
                services.AddSingleton<ISearchCache>(sp => new SpyingSearchCache(
                    (ISearchCache)ActivatorUtilities.CreateInstance(sp, cache.ImplementationType!), _invalidatedTrips));

                // Booking: nothing is booked by the simulation then, so an invalidation can only come from seat sales.
                services.Remove(services.Last(d => d.ServiceType == typeof(IOrderBookingService)));
                services.AddSingleton<IOrderBookingService>(new NoBookingService());
            }),
        };
        await _factory.InitializeAsync();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Search_without_a_date_is_a_validation_problem()
    {
        var response = await _factory.CreateClient().GetAsync("/api/public/trips/search?fromCityId=1&toCityId=2&kg=5&desi=10");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("Date", out _), body.RootElement.ToString());
    }

    [Fact]
    public async Task A_trip_of_an_inactive_company_cannot_be_booked()
    {
        var trip = await FindTripAsync();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Companies.Where(c => c.Id == trip.CompanyId).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false));
        }

        var result = await BookThroughTheRealServiceAsync(trip);

        Assert.False(result.Succeeded);
        Assert.Equal(BookingError.TripNotBookable, result.Error);
    }

    [Fact]
    public async Task A_trip_of_an_inactive_bus_cannot_be_booked()
    {
        var trip = await FindTripAsync();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Buses.Where(b => b.Id == trip.BusId).ExecuteUpdateAsync(s => s.SetProperty(b => b.IsActive, false));
        }

        var result = await BookThroughTheRealServiceAsync(trip);

        Assert.False(result.Succeeded);
        Assert.Equal(BookingError.TripNotBookable, result.Error);
    }

    [Fact]
    public async Task Seat_sales_by_the_simulation_drop_the_cached_search_for_that_trip()
    {
        Assert.Empty(_invalidatedTrips);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SimulationEngine>().RunTickAsync();
        }

        Assert.NotEmpty(_invalidatedTrips);
    }

    /// <summary>The real booking service, built by hand because the test host registers a stand-in for it.</summary>
    private async Task<BookingResult> BookThroughTheRealServiceAsync(Trip trip)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var booking = ActivatorUtilities.CreateInstance<OrderBookingService>(scope.ServiceProvider);
        return await booking.BookAsync(new BookingRequest(
            trip.Id, trip.FromStopId, trip.ToStopId, 5m, 9m, "Test kolisi",
            "Test Gönderen", "5550000001", "gonderen@example.com", "Test Alıcı", "5550000002", "4242"));
    }

    /// <summary>A future scheduled trip whose company and bus are both active.</summary>
    private async Task<Trip> FindTripAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trip = await db.Trips
            .Include(t => t.Stops)
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureAt > DateTime.UtcNow
                && db.Companies.Any(c => c.Id == t.CompanyId && c.IsActive)
                && db.Buses.Any(b => b.Id == t.BusId && b.IsActive))
            .OrderBy(t => t.DepartureAt)
            .FirstOrDefaultAsync() ?? throw new InvalidOperationException("No bookable seeded trip.");
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        return new Trip(trip.Id, trip.CompanyId, trip.BusId, stops[0].Id, stops[^1].Id);
    }

    private sealed class NoBookingService : IOrderBookingService
    {
        public Task<BookingResult> BookAsync(BookingRequest request, CancellationToken ct = default) =>
            Task.FromResult(BookingResult.Failure(BookingError.NoCapacity));
    }

    private sealed class SpyingSearchCache(ISearchCache inner, HashSet<int> invalidated) : ISearchCache
    {
        public Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, Func<T, IEnumerable<int>> tripIds) =>
            inner.GetOrCreateAsync(key, factory, tripIds);

        public void InvalidateTrip(int tripId)
        {
            invalidated.Add(tripId);
            inner.InvalidateTrip(tripId);
        }
    }
}
