using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObiKargo.Api.Common;
using ObiKargo.Api.Data;
using ObiKargo.Api.Data.Seed;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Features.Admin.Shipments;
using ObiKargo.Api.Features.Auth;

namespace ObiKargo.Api.Tests;

public class ShipmentsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record CreatedOrder(
        int Id,
        int CompanyId,
        DateTime TripDepartureAt,
        string FromCity,
        string FromDistrict,
        string FromStationName,
        string ToCity);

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
    /// Inserts one order on a seeded trip of the given company (optionally on a given Istanbul day). Tracking numbers are
    /// unique per test so the tests stay independent even though they share the fixture database.
    /// </summary>
    private async Task<CreatedOrder> CreateOrderAsync(
        int companyId,
        string trackingNumber,
        OrderStatus status,
        DateOnly? day = null,
        DateTime? createdAt = null,
        string? description = "Test kolisi",
        decimal? actualKg = null,
        decimal? actualDesi = null,
        decimal? priceDifference = null,
        bool withEvents = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var trips = db.Trips
            .Include(t => t.Stops).ThenInclude(s => s.Station).ThenInclude(s => s.District).ThenInclude(d => d.City)
            .Where(t => t.CompanyId == companyId);
        if (day is { } localDay)
        {
            var (startUtc, endUtc) = IstanbulTime.DayRangeUtc(localDay);
            trips = trips.Where(t => t.DepartureAt >= startUtc && t.DepartureAt < endUtc);
        }

        var trip = await trips.OrderBy(t => t.DepartureAt).ThenBy(t => t.Id).FirstAsync();
        var stops = trip.Stops.OrderBy(s => s.Sequence).ToList();
        var fromStop = stops[0];
        var toStop = stops[^1];
        var now = createdAt ?? DateTime.UtcNow;

        var order = new Order
        {
            TrackingNumber = trackingNumber,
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
            Cargo = new Cargo
            {
                Description = description,
                DeclaredKg = 5m,
                DeclaredDesi = 9m,
                ActualKg = actualKg,
                ActualDesi = actualDesi,
                PriceDifference = priceDifference,
                MeasuredAt = actualKg is null && actualDesi is null ? null : now.AddHours(1),
            },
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

        if (withEvents)
        {
            order.Events.Add(new ShipmentEvent
            {
                Type = ShipmentEventType.OrderCreated,
                OccurredAt = now,
                Note = "Ödeme alındı.",
            });
            order.Events.Add(new ShipmentEvent
            {
                Type = ShipmentEventType.AcceptedAtStation,
                StationId = fromStop.StationId,
                OccurredAt = now.AddHours(1),
                Note = "Ölçüm yapıldı.",
            });
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new CreatedOrder(
            order.Id,
            companyId,
            trip.DepartureAt,
            fromStop.Station.District.City.Name,
            fromStop.Station.District.Name,
            fromStop.Station.Name,
            toStop.Station.District.City.Name);
    }

    [Fact]
    public async Task Company_user_sees_only_its_own_orders_and_cannot_widen_scope()
    {
        var (companyClient, companyUser) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var ownCompanyId = companyUser.CompanyId!.Value;
        var otherCompanyId = await CompanyIdAsync(1);
        Assert.NotEqual(ownCompanyId, otherCompanyId);

        var own = await CreateOrderAsync(ownCompanyId, "OBK9000000001", OrderStatus.Paid);
        var foreign = await CreateOrderAsync(otherCompanyId, "OBK9000000002", OrderStatus.Paid);

        var ownPage = await companyClient.GetFromJsonAsync<Paged<ShipmentListItem>>(
            "/api/admin/shipments?trackingNumber=OBK9000000001");
        Assert.Contains(ownPage!.Items, i => i.OrderId == own.Id);

        var foreignPage = await companyClient.GetFromJsonAsync<Paged<ShipmentListItem>>(
            "/api/admin/shipments?trackingNumber=OBK9000000002");
        Assert.Empty(foreignPage!.Items);
        Assert.Equal(0, foreignPage.TotalCount);

        // The companyId parameter is ignored for a company user, so it cannot be used to see another company.
        var widened = await companyClient.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={otherCompanyId}&trackingNumber=OBK9000000002");
        Assert.Empty(widened!.Items);

        var all = await companyClient.GetFromJsonAsync<Paged<ShipmentListItem>>("/api/admin/shipments?pageSize=100");
        Assert.All(all!.Items, i => Assert.Equal(ownCompanyId, i.CompanyId));
        Assert.DoesNotContain(all.Items, i => i.OrderId == foreign.Id);
    }

    [Fact]
    public async Task Site_admin_sees_every_company_and_can_filter_by_company()
    {
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var firstCompanyId = await CompanyIdAsync(0);
        var secondCompanyId = await CompanyIdAsync(1);

        var firstOrder = await CreateOrderAsync(firstCompanyId, "OBK9000000011", OrderStatus.Paid);
        var secondOrder = await CreateOrderAsync(secondCompanyId, "OBK9000000012", OrderStatus.Paid);

        var all = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>("/api/admin/shipments?pageSize=100");
        Assert.Contains(all!.Items, i => i.OrderId == firstOrder.Id);
        Assert.Contains(all.Items, i => i.OrderId == secondOrder.Id);

        var onlyFirst = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={firstCompanyId}&pageSize=100");
        Assert.All(onlyFirst!.Items, i => Assert.Equal(firstCompanyId, i.CompanyId));
        Assert.Contains(onlyFirst.Items, i => i.OrderId == firstOrder.Id);
        Assert.DoesNotContain(onlyFirst.Items, i => i.OrderId == secondOrder.Id);

        var onlySecond = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={secondCompanyId}&pageSize=100");
        Assert.All(onlySecond!.Items, i => Assert.Equal(secondCompanyId, i.CompanyId));
        Assert.Contains(onlySecond.Items, i => i.OrderId == secondOrder.Id);
        Assert.DoesNotContain(onlySecond.Items, i => i.OrderId == firstOrder.Id);
    }

    [Fact]
    public async Task Another_companys_detail_is_404_for_company_user_but_visible_to_site_admin()
    {
        var (companyClient, _) = await SignInAsync(DbSeeder.CompanyAdminEmail, ApiFactory.CompanyPassword);
        var otherCompanyId = await CompanyIdAsync(1);
        var order = await CreateOrderAsync(
            otherCompanyId, "OBK9000000021", OrderStatus.InTransit, description: "Kırılabilir koli", withEvents: true);

        var forbidden = await companyClient.GetAsync($"/api/admin/shipments/{order.Id}");
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);
        var detail = await admin.GetFromJsonAsync<ShipmentDetail>($"/api/admin/shipments/{order.Id}");

        Assert.NotNull(detail);
        Assert.Equal(order.Id, detail!.Shipment.OrderId);
        Assert.Equal("Test Gönderen", detail.Shipment.SenderName);
        Assert.Equal("Test Alıcı", detail.Shipment.ReceiverName);
        Assert.Equal("5550000001", detail.SenderPhone);
        Assert.Equal("gonderen@example.com", detail.SenderEmail);
        Assert.Equal("5550000002", detail.ReceiverPhone);
        Assert.Equal("Kırılabilir koli", detail.Description);
        Assert.Equal(order.FromCity, detail.Shipment.FromCity);
        Assert.Equal(order.ToCity, detail.Shipment.ToCity);
        Assert.Equal("Yolda", detail.Shipment.StatusText);

        Assert.Equal(2, detail.Events.Count);
        Assert.Equal(nameof(ShipmentEventType.OrderCreated), detail.Events[0].Type);
        Assert.Equal("Sipariş oluşturuldu", detail.Events[0].Title);
        Assert.Null(detail.Events[0].CityName);
        Assert.Equal(nameof(ShipmentEventType.AcceptedAtStation), detail.Events[1].Type);
        Assert.Equal("Kargo teslim alındı", detail.Events[1].Title);
        Assert.Equal(order.FromCity, detail.Events[1].CityName);
        Assert.Equal(order.FromDistrict, detail.Events[1].DistrictName);
        Assert.Equal(order.FromStationName, detail.Events[1].StationName);
        Assert.True(detail.Events[0].OccurredAt < detail.Events[1].OccurredAt);

        var payment = Assert.Single(detail.Payments);
        Assert.Equal("Charge", payment.Type);
        Assert.Equal("Succeeded", payment.Status);
        Assert.Equal(148.00m, payment.Amount);
        Assert.Equal("4242", payment.CardLast4);

        var missing = await admin.GetAsync("/api/admin/shipments/999999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task List_filters_by_status_tracking_number_and_Istanbul_day_and_paginates()
    {
        var companyId = await CompanyIdAsync(2);
        var today = IstanbulTime.LocalDate(DateTime.UtcNow);
        var firstDay = today.AddDays(2);
        var secondDay = today.AddDays(3);
        var now = DateTime.UtcNow;

        var inTransit = await CreateOrderAsync(companyId, "OBK9000000031", OrderStatus.InTransit, firstDay, now.AddHours(-2));
        var deliveredSecondDay = await CreateOrderAsync(companyId, "OBK9000000032", OrderStatus.Delivered, secondDay, now.AddHours(-1));
        var deliveredFirstDay = await CreateOrderAsync(companyId, "OBK9000000033", OrderStatus.Delivered, firstDay, now);

        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        // Status is case-insensitive.
        var delivered = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&status=delivered&pageSize=100");
        Assert.Equal(2, delivered!.TotalCount);
        Assert.Equal([deliveredFirstDay.Id, deliveredSecondDay.Id], delivered.Items.Select(i => i.OrderId));
        Assert.All(delivered.Items, i => Assert.Equal("Teslim edildi", i.StatusText));

        // Tracking numbers are stored uppercase but the filter accepts lowercase input.
        var tracked = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&trackingNumber=obk9000000031");
        var trackedItem = Assert.Single(tracked!.Items);
        Assert.Equal(inTransit.Id, trackedItem.OrderId);
        Assert.Equal("InTransit", trackedItem.Status);
        Assert.Equal("Yolda", trackedItem.StatusText);
        Assert.Equal(5m, trackedItem.DeclaredKg);
        Assert.Equal(9m, trackedItem.DeclaredDesi);
        Assert.Equal(inTransit.FromCity, trackedItem.FromCity);
        Assert.Equal(inTransit.ToCity, trackedItem.ToCity);
        Assert.Equal(inTransit.TripDepartureAt, trackedItem.TripDepartureAt);

        // The date filter is a local (Europe/Istanbul) day of the trip departure.
        var dateText = firstDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var byDay = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&date={dateText}&pageSize=100");
        Assert.Equal(2, byDay!.TotalCount);
        Assert.Equal([inTransit.Id, deliveredFirstDay.Id], byDay.Items.Select(i => i.OrderId).Order());
        Assert.All(byDay.Items, i => Assert.Equal(firstDay, IstanbulTime.LocalDate(i.TripDepartureAt)));

        // CreatedAt desc, then Id desc, with a total count independent of the page.
        var page1 = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&page=1&pageSize=2");
        Assert.Equal(3, page1!.TotalCount);
        Assert.Equal([deliveredFirstDay.Id, deliveredSecondDay.Id], page1.Items.Select(i => i.OrderId));

        var page2 = await admin.GetFromJsonAsync<Paged<ShipmentListItem>>(
            $"/api/admin/shipments?companyId={companyId}&page=2&pageSize=2");
        Assert.Equal(3, page2!.TotalCount);
        Assert.Equal(inTransit.Id, Assert.Single(page2.Items).OrderId);
    }

    [Fact]
    public async Task Invalid_status_is_a_validation_problem()
    {
        var (admin, _) = await SignInAsync(DbSeeder.SiteAdminEmail, ApiFactory.SiteAdminPassword);

        var response = await admin.GetAsync("/api/admin/shipments?status=Kargoda");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.True(problem!.Errors.ContainsKey("Status"));
    }

    [Fact]
    public async Task Shipment_endpoints_need_a_token()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/shipments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/shipments/1")).StatusCode);
    }
}
