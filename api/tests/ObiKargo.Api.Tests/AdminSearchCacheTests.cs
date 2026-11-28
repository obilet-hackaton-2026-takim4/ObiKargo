using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Auth;
using ObiKargo.Api.Features.Search;

namespace ObiKargo.Api.Tests;

/// <summary>
/// Trip search is cached for a few seconds. An admin action that takes a trip off sale must drop it from that cache
/// at once, otherwise customers keep seeing and picking a cancelled trip until the cache expires.
/// </summary>
public class AdminSearchCacheTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_cancelled_trip_disappears_from_the_customer_search_at_once()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = DbSeeder.CompanyAdminEmail, Password = ApiFactory.CompanyPassword });
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken);

        // A future trip of the company that customers can actually find and book right now.
        var candidates = await FindBookableTripsAsync();
        TripCandidate? picked = null;
        foreach (var candidate in candidates)
        {
            if ((await SearchAsync(candidate)).Any(r => r.TripId == candidate.TripId))
            {
                picked = candidate;
                break;
            }
        }
        Assert.NotNull(picked);

        var cancel = await client.PostAsync($"/api/admin/trips/{picked.TripId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        Assert.DoesNotContain(await SearchAsync(picked), r => r.TripId == picked.TripId);
    }

    [Fact]
    public async Task A_trip_of_a_passive_bus_disappears_from_the_customer_search_at_once()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = DbSeeder.CompanyAdminEmail, Password = ApiFactory.CompanyPassword });
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken);

        TripCandidate? picked = null;
        foreach (var candidate in await FindBookableTripsAsync())
        {
            if ((await SearchAsync(candidate)).Any(r => r.TripId == candidate.TripId))
            {
                picked = candidate;
                break;
            }
        }
        Assert.NotNull(picked);

        // Booking refuses a trip whose bus is passive, so search must not offer it either (nor serve it from cache).
        var deactivate = await client.PostAsJsonAsync($"/api/admin/buses/{picked.BusId}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.DoesNotContain(await SearchAsync(picked), r => r.TripId == picked.TripId);

        // Put the bus back for the other tests. Its trips reappear in search once the short cache entry expires.
        var reactivate = await client.PostAsJsonAsync($"/api/admin/buses/{picked.BusId}/status", new { isActive = true });
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);
    }

    private async Task<List<TripSearchResult>> SearchAsync(TripCandidate candidate) =>
        await factory.CreateClient().GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/public/trips/search?fromCityId={candidate.FromCityId}&toCityId={candidate.ToCityId}&date={candidate.Day:yyyy-MM-dd}&kg=1&desi=1")
        ?? [];

    /// <summary>Tomorrow-or-later scheduled trips of the first company that carry no orders, with their end cities.</summary>
    private async Task<List<TripCandidate>> FindBookableTripsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var companyId = await db.Companies.OrderBy(c => c.Id).Select(c => c.Id).FirstAsync();
        var notBefore = DateTime.UtcNow.AddDays(1);

        var trips = await db.Trips
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Where(t => t.CompanyId == companyId && t.Status == TripStatus.Scheduled && t.DepartureAt > notBefore)
            .Where(t => !db.Orders.Any(o => o.TripId == t.Id))
            .OrderBy(t => t.DepartureAt)
            .Take(40)
            .ToListAsync();

        return trips.Select(trip =>
        {
            var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
            return new TripCandidate(
                trip.Id,
                trip.BusId,
                stops.First().Station.District.CityId,
                stops.Last().Station.District.CityId,
                IstanbulTime.LocalDate(trip.DepartureAt));
        }).ToList();
    }

    private sealed record TripCandidate(int TripId, int BusId, int FromCityId, int ToCityId, DateOnly Day);
}
