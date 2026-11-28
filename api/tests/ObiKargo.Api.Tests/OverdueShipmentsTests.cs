using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

/// <summary>
/// The <c>notDroppedOff</c> filter of the admin shipment list: orders paid online that the sender never brought to
/// the station. They are still Paid although the bus has left their boarding stop, and nothing cancels them by itself.
/// The tests share the fixture database, so each one works on a company of its own.
/// </summary>
public class OverdueShipmentsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int _trackingSequence;

    private async Task<(HttpClient Client, MeResponse User)> SignInAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return (client, login.User);
    }

    private async Task<int> CompanyIdAsync(int index)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Companies.OrderBy(c => c.Id).Skip(index).Select(c => c.Id).FirstAsync();
    }

    /// <summary>
    /// A trip of the company that follows the stops of one of its seeded trips, moved in time so that the stop
    /// <paramref name="stopSequence"/> leaves at <paramref name="stopDepartureUtc"/>. The seed only holds today's and
    /// future trips, so a departed one has to be made here.
    /// </summary>
    private async Task<Trip> CreateTripAsync(int companyId, int stopSequence, DateTime stopDepartureUtc)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var template = await db.Trips.AsNoTracking()
            .Include(t => t.Stops)
            .Where(t => t.CompanyId == companyId)
            .OrderBy(t => t.Id)
            .FirstAsync();
        var busId = await db.Buses.Where(b => b.CompanyId == companyId).Select(b => b.Id).FirstAsync();

        var shift = stopDepartureUtc - template.Stops.Single(s => s.Sequence == stopSequence).DepartureAt!.Value;
        var trip = new Trip
        {
            CompanyId = companyId,
            BusId = busId,
            DepartureAt = template.DepartureAt + shift,
            ArrivalAt = template.ArrivalAt + shift,
            // Left Scheduled on purpose: the filter reads the stop's departure time, not the trip status the
            // simulation job moves later.
            Status = TripStatus.Scheduled,
            IsSimulated = true,
            CreatedAt = DateTime.UtcNow,
            Stops = template.Stops.OrderBy(s => s.Sequence).Select(s => new TripStop
            {
                Sequence = s.Sequence,
                StationId = s.StationId,
                ArrivalAt = s.ArrivalAt + shift,
                DepartureAt = s.DepartureAt + shift,
                DistanceFromStartKm = s.DistanceFromStartKm,
            }).ToList(),
        };
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    /// <summary>An order row written directly; it boards at stop <paramref name="fromSequence"/> of the trip.</summary>
    private async Task<Order> CreateOrderAsync(
        int companyId,
        Trip trip,
        OrderStatus status,
        int fromSequence = 0,
        DateTime? createdAt = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        var fromStop = stops[fromSequence];
        var toStop = stops[^1];
        var now = createdAt ?? DateTime.UtcNow;

        var order = new Order
        {
            TrackingNumber = $"OBK95{Interlocked.Increment(ref _trackingSequence):D7}",
            CompanyId = companyId,
            TripId = trip.Id,
            FromStopId = fromStop.Id,
            ToStopId = toStop.Id,
            Status = status,
            ReceiverFullName = "Test Alıcı",
            ReceiverPhone = "5550000002",
            DeclaredPrice = 148.00m,
            TotalPrice = 148.00m,
            TariffBaseFee = 60m,
            TariffPricePerUnit = 4.5m,
            TariffPricePerUnitKm = 0.012m,
            DistanceKm = toStop.DistanceFromStartKm - fromStop.DistanceFromStartKm,
            KvkkAcceptedAt = now,
            TermsAcceptedAt = now,
            CreatedAt = now,
            Customer = new Customer
            {
                FullName = "Test Gönderen",
                Phone = "5550000001",
                Email = "gonderen@example.com",
                CreatedAt = now,
            },
            Cargo = new Cargo { Description = "Test kolisi", DeclaredKg = 5m, DeclaredDesi = 9m },
            Payments =
            [
                new Payment
                {
                    Type = PaymentType.Charge,
                    Status = PaymentStatus.Succeeded,
                    Amount = 148.00m,
                    CardLast4 = "4242",
                    CreatedAt = now,
                },
            ],
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    [Fact]
    public async Task NotDroppedOff_lists_paid_orders_whose_boarding_stop_has_departed_and_counts_them()
    {
        var companyId = await CompanyIdAsync(2);
        var now = DateTime.UtcNow;
        var departed = await CreateTripAsync(companyId, 0, now.AddHours(-3));
        var upcoming = await CreateTripAsync(companyId, 0, now.AddDays(1));

        var newerOverdue = await CreateOrderAsync(companyId, departed, OrderStatus.Paid, createdAt: now.AddHours(-4));
        var olderOverdue = await CreateOrderAsync(companyId, departed, OrderStatus.Paid, createdAt: now.AddHours(-5));
        await CreateOrderAsync(companyId, upcoming, OrderStatus.Paid);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        // The total counts every match, whatever the page size.
        var page1 = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&notDroppedOff=true&pageSize=1");
        Assert.Equal(2, page1!.TotalCount);
        var item = Assert.Single(page1.Items);
        Assert.Equal(newerOverdue.Id, item.OrderId);
        Assert.Equal("Paid", item.Status);
        Assert.Equal("Teslim bekleniyor", item.StatusText);
        Assert.Equal(departed.DepartureAt, item.TripDepartureAt);

        var page2 = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&notDroppedOff=true&pageSize=1&page=2");
        Assert.Equal(2, page2!.TotalCount);
        Assert.Equal(olderOverdue.Id, Assert.Single(page2.Items).OrderId);

        // It narrows the other filters instead of replacing them.
        var tracked = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&notDroppedOff=true&trackingNumber={olderOverdue.TrackingNumber.ToLowerInvariant()}");
        Assert.Equal(olderOverdue.Id, Assert.Single(tracked!.Items).OrderId);
    }

    [Fact]
    public async Task NotDroppedOff_leaves_out_a_paid_order_on_a_trip_that_has_not_departed()
    {
        var companyId = await CompanyIdAsync(3);
        var now = DateTime.UtcNow;
        var upcoming = await CreateTripAsync(companyId, 0, now.AddDays(1));
        var departed = await CreateTripAsync(companyId, 0, now.AddHours(-3));

        var overdue = await CreateOrderAsync(companyId, departed, OrderStatus.Paid);
        var stillExpected = await CreateOrderAsync(companyId, upcoming, OrderStatus.Paid);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var filtered = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&notDroppedOff=true");
        Assert.Equal([overdue.Id], filtered!.Items.Select(i => i.OrderId));
        Assert.Equal(1, filtered.TotalCount);

        // The order is in the list once the filter is off, so the result above is not due to the order being missing.
        var unfiltered = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>($"/api/admin/shipments?companyId={companyId}");
        Assert.Contains(unfiltered!.Items, i => i.OrderId == stillExpected.Id);
    }

    [Fact]
    public async Task NotDroppedOff_leaves_out_cancelled_and_delivered_orders_on_a_departed_trip()
    {
        var companyId = await CompanyIdAsync(4);
        var departed = await CreateTripAsync(companyId, 0, DateTime.UtcNow.AddHours(-3));

        var paid = await CreateOrderAsync(companyId, departed, OrderStatus.Paid);
        await CreateOrderAsync(companyId, departed, OrderStatus.Accepted);
        await CreateOrderAsync(companyId, departed, OrderStatus.Cancelled);
        await CreateOrderAsync(companyId, departed, OrderStatus.Delivered);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var filtered = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&notDroppedOff=true");

        Assert.Equal([paid.Id], filtered!.Items.Select(i => i.OrderId));
        Assert.Equal(1, filtered.TotalCount);
    }

    [Fact]
    public async Task NotDroppedOff_judges_the_boarding_stop_not_the_trips_first_stop()
    {
        var companyId = await CompanyIdAsync(5);
        var now = DateTime.UtcNow;
        // Every seeded route needs at least 50 minutes from the first stop to the second one's departure, so the bus
        // has left the first stop while the second one is still ahead of it.
        var rolling = await CreateTripAsync(companyId, 1, now.AddMinutes(30));
        var rollingPast = await CreateTripAsync(companyId, 1, now.AddMinutes(-30));

        var boardedLate = await CreateOrderAsync(companyId, rolling, OrderStatus.Paid, fromSequence: 1);
        var missedFirstStop = await CreateOrderAsync(companyId, rolling, OrderStatus.Paid, fromSequence: 0);
        var missedSecondStop = await CreateOrderAsync(companyId, rollingPast, OrderStatus.Paid, fromSequence: 1);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var filtered = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&notDroppedOff=true");

        Assert.Equal(new[] { missedSecondStop.Id, missedFirstStop.Id }.Order(), filtered!.Items.Select(i => i.OrderId).Order());
        Assert.Equal(2, filtered.TotalCount);
        Assert.DoesNotContain(filtered.Items, i => i.OrderId == boardedLate.Id);
    }

    [Fact]
    public async Task Company_user_does_not_see_another_companys_overdue_order()
    {
        var now = DateTime.UtcNow;
        var (companyClient, companyUser) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var ownCompanyId = companyUser.CompanyId!.Value;
        int otherCompanyId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            otherCompanyId = await db.Companies.Where(c => c.Id != ownCompanyId).OrderBy(c => c.Id).Select(c => c.Id).FirstAsync();
        }

        var ownDeparted = await CreateTripAsync(ownCompanyId, 0, now.AddHours(-3));
        var ownUpcoming = await CreateTripAsync(ownCompanyId, 0, now.AddDays(1));
        var otherDeparted = await CreateTripAsync(otherCompanyId, 0, now.AddHours(-3));

        var ownOverdue = await CreateOrderAsync(ownCompanyId, ownDeparted, OrderStatus.Paid);
        await CreateOrderAsync(ownCompanyId, ownUpcoming, OrderStatus.Paid);
        var foreignOverdue = await CreateOrderAsync(otherCompanyId, otherDeparted, OrderStatus.Paid);

        var filtered = await companyClient.GetFromJsonAsync<Paged<ShipmentListItem>>("/api/admin/shipments?notDroppedOff=true");
        Assert.Equal([ownOverdue.Id], filtered!.Items.Select(i => i.OrderId));
        Assert.Equal(1, filtered.TotalCount);

        // Naming the other company does not widen the scope: the answer still holds own orders only.
        var widened = await companyClient.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={otherCompanyId}&notDroppedOff=true");
        Assert.Equal([ownOverdue.Id], widened!.Items.Select(i => i.OrderId));

        var probed = await companyClient.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?notDroppedOff=true&trackingNumber={foreignOverdue.TrackingNumber}");
        Assert.Empty(probed!.Items);
        Assert.Equal(0, probed.TotalCount);
    }

    [Fact]
    public async Task Without_the_parameter_the_list_is_unchanged()
    {
        var companyId = await CompanyIdAsync(6);
        var now = DateTime.UtcNow;
        var departed = await CreateTripAsync(companyId, 0, now.AddHours(-3));
        var upcoming = await CreateTripAsync(companyId, 0, now.AddDays(1));

        var overduePaid = await CreateOrderAsync(companyId, departed, OrderStatus.Paid);
        var cancelled = await CreateOrderAsync(companyId, departed, OrderStatus.Cancelled, createdAt: now.AddHours(-1));
        var delivered = await CreateOrderAsync(companyId, departed, OrderStatus.Delivered, createdAt: now.AddHours(-2));
        var upcomingPaid = await CreateOrderAsync(companyId, upcoming, OrderStatus.Paid, createdAt: now.AddHours(-3));

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        // Every order of the company, whatever its status or departure: CreatedAt desc, then Id desc.
        var unfiltered = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>($"/api/admin/shipments?companyId={companyId}");
        int[] everyOrder = [overduePaid.Id, cancelled.Id, delivered.Id, upcomingPaid.Id];
        Assert.Equal(everyOrder, unfiltered!.Items.Select(i => i.OrderId));
        Assert.Equal(everyOrder.Length, unfiltered.TotalCount);

        // An explicit false behaves like a missing parameter.
        var explicitlyOff = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&notDroppedOff=false");
        Assert.Equal(everyOrder, explicitlyOff!.Items.Select(i => i.OrderId));
        Assert.Equal(everyOrder.Length, explicitlyOff.TotalCount);
    }
}
