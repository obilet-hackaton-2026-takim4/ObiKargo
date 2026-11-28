using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Data;

namespace ObiKargo.Api.Tests;

public class UtcConventionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Dates_read_from_the_database_are_utc()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var stop = await db.TripStops.AsNoTracking().FirstAsync(s => s.ArrivalAt != null && s.DepartureAt != null);

        Assert.Equal(DateTimeKind.Utc, stop.ArrivalAt!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, stop.DepartureAt!.Value.Kind);
    }
}
