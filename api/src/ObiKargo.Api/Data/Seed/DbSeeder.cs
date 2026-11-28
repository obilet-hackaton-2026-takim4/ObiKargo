using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ObiKargo.Api.Common;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Capacity;

namespace ObiKargo.Api.Data.Seed;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>Passwords of the demo back-office users. Override on any server that is reachable from the internet.</summary>
    public string SiteAdminPassword { get; set; } = "Admin123!";
    public string CompanyUserPassword { get; set; } = "Firma123!";
}

/// <summary>
/// Fills an empty database with dummy data and keeps trips available for the next
/// <see cref="SeedCatalog.TripHorizonDays"/> days. Every step is idempotent, so it is safe to run on each start.
/// </summary>
public sealed class DbSeeder(
    AppDbContext db,
    IPasswordHasher<AdminUser> hasher,
    IOptions<SeedOptions> seedOptions,
    IOptions<CapacityOptions> capacityOptions,
    TimeProvider clock,
    ILogger<DbSeeder> logger)
{
    public const string SiteAdminEmail = "admin@obikargo.test";
    public const string CompanyAdminEmail = "firma@obikargo.test";
    public const string CompanyStaffEmail = "personel@obikargo.test";
    public const string SecondCompanyAdminEmail = "firma2@obikargo.test";

    private static readonly int[] CompanyPlatePrefixes = [34, 6, 35, 61, 35, 7, 6, 16, 1, 34];
    private const int BusesPerCompany = 4;

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedGeographyAsync(ct);
        await SeedStationsAsync(ct);
        await SeedFleetAsync(ct);
        await SeedIdentityAsync(ct);
        var added = await EnsureTripsAsync(ct);
        logger.LogInformation("Seed finished. Trips added in this run: {Added}", added);
    }

    private sealed record CitySeed(int PlateCode, string Name, List<string> Districts);

    public static IReadOnlyList<(int PlateCode, string Name, IReadOnlyList<string> Districts)> LoadGeography()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith("tr-geography.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        var cities = JsonSerializer.Deserialize<List<CitySeed>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        return cities.Select(c => (c.PlateCode, c.Name, (IReadOnlyList<string>)c.Districts)).ToList();
    }

    private async Task SeedGeographyAsync(CancellationToken ct)
    {
        if (await db.Cities.AnyAsync(ct))
        {
            return;
        }

        foreach (var (plateCode, name, districts) in LoadGeography())
        {
            db.Cities.Add(new City
            {
                PlateCode = plateCode,
                Name = name,
                Districts = districts.Select(d => new District { Name = d }).ToList(),
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedStationsAsync(CancellationToken ct)
    {
        if (await db.Stations.AnyAsync(ct))
        {
            return;
        }

        var districts = await db.Districts
            .Select(d => new { d.Id, d.Name, City = d.City.Name })
            .ToDictionaryAsync(d => (d.City, d.Name), d => d.Id, ct);

        foreach (var station in SeedCatalog.Stations)
        {
            if (!districts.TryGetValue((station.City, station.District), out var districtId))
            {
                throw new InvalidOperationException($"Seed station '{station.Name}' points at unknown district {station.City}/{station.District}.");
            }

            db.Stations.Add(new Station { DistrictId = districtId, Name = station.Name });
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedFleetAsync(CancellationToken ct)
    {
        if (await db.Companies.AnyAsync(ct))
        {
            return;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var models = SeedCatalog.BusModels
            .Select(m => new BusModel
            {
                Brand = m.Brand,
                Model = m.Model,
                SeatCount = m.SeatCount,
                LuggageCapacityKg = m.LuggageKg,
                LuggageCapacityDesi = m.LuggageDesi,
            })
            .ToList();
        db.BusModels.AddRange(models);

        for (var c = 0; c < SeedCatalog.Companies.Count; c++)
        {
            var seed = SeedCatalog.Companies[c];
            var company = new Company { Name = seed.Name, Slug = seed.Slug, Phone = seed.Phone, CreatedAt = now };
            company.Tariffs.Add(new Tariff
            {
                Name = "Standart Tarife",
                BaseFee = seed.BaseFee,
                PricePerUnit = seed.PricePerUnit,
                PricePerUnitKm = seed.PricePerUnitKm,
                ValidFrom = now.Date,
                IsActive = true,
            });

            for (var b = 0; b < BusesPerCompany; b++)
            {
                company.Buses.Add(new Bus
                {
                    BusModel = models[(c + b) % models.Count],
                    PlateNumber = $"{CompanyPlatePrefixes[c]:00} OBK {(c + 1) * 100 + b + 1}",
                });
            }

            db.Companies.Add(company);
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedIdentityAsync(CancellationToken ct)
    {
        // Permissions are synced on every start so a newly added key reaches existing databases.
        var existingKeys = await db.Permissions.Select(p => p.Key).ToListAsync(ct);
        foreach (var (key, description) in Permissions.All.Where(p => !existingKeys.Contains(p.Key)))
        {
            db.Permissions.Add(new Permission { Key = key, Description = description });
        }
        await db.SaveChangesAsync(ct);

        if (await db.Roles.AnyAsync(ct))
        {
            return;
        }

        var permissions = await db.Permissions.ToDictionaryAsync(p => p.Key, ct);
        Role NewRole(string name, bool siteLevel, IEnumerable<string> keys) => new()
        {
            Name = name,
            IsSiteLevel = siteLevel,
            Permissions = keys.Select(k => new RolePermission { Permission = permissions[k] }).ToList(),
        };

        var siteAdmin = NewRole(RoleNames.SiteAdmin, true, Permissions.All.Keys);
        var companyAdmin = NewRole(RoleNames.CompanyAdmin, false,
        [
            Permissions.TripsView, Permissions.TripsManage, Permissions.BusesManage, Permissions.TariffsManage,
            Permissions.ShipmentsView, Permissions.ShipmentsMeasure, Permissions.ReportsView, Permissions.UsersManage,
            Permissions.TicketsView, Permissions.TicketsManage,
        ]);
        var companyStaff = NewRole(RoleNames.CompanyStaff, false,
            [Permissions.TripsView, Permissions.ShipmentsView, Permissions.ShipmentsMeasure]);
        db.Roles.AddRange(siteAdmin, companyAdmin, companyStaff);

        var companies = await db.Companies.OrderBy(c => c.Id).Take(2).ToListAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var options = seedOptions.Value;

        AdminUser NewUser(string email, string fullName, int? companyId, string password, Role role)
        {
            var user = new AdminUser
            {
                Email = email,
                FullName = fullName,
                CompanyId = companyId,
                PasswordHash = string.Empty,
                CreatedAt = now,
                Roles = [new AdminUserRole { Role = role }],
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            return user;
        }

        db.AdminUsers.AddRange(
            NewUser(SiteAdminEmail, "Site Yöneticisi", null, options.SiteAdminPassword, siteAdmin),
            NewUser(CompanyAdminEmail, "Firma Yetkilisi", companies[0].Id, options.CompanyUserPassword, companyAdmin),
            NewUser(CompanyStaffEmail, "Gişe Personeli", companies[0].Id, options.CompanyUserPassword, companyStaff),
            NewUser(SecondCompanyAdminEmail, "İkinci Firma Yetkilisi", companies[1].Id, options.CompanyUserPassword, companyAdmin));

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Creates the seeded timetable for every day in the horizon that has no simulated trips yet.
    /// The simulation job calls this too, so the horizon keeps rolling forward.
    /// </summary>
    /// <returns>Number of trips added.</returns>
    public async Task<int> EnsureTripsAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = IstanbulTime.LocalDate(now);

        var stationIds = await LoadStationIdsAsync(ct);
        var companies = await db.Companies
            .Include(c => c.Buses).ThenInclude(b => b.BusModel)
            .OrderBy(c => c.Id)
            .Take(SeedCatalog.Companies.Count)
            .ToListAsync(ct);

        var added = 0;
        for (var offset = 0; offset < SeedCatalog.TripHorizonDays; offset++)
        {
            var day = today.AddDays(offset);
            var (start, end) = IstanbulTime.DayRangeUtc(day);
            if (await db.Trips.AnyAsync(t => t.IsSimulated && t.DepartureAt >= start && t.DepartureAt < end, ct))
            {
                continue;
            }

            var trips = BuildTimetable(day, companies, stationIds, capacityOptions.Value, now);
            db.Trips.AddRange(trips);
            await db.SaveChangesAsync(ct);
            added += trips.Count;
        }

        return added;
    }

    /// <summary>Every company runs two routes in both directions once a day. Deterministic per day.</summary>
    public static List<Trip> BuildTimetable(
        DateOnly day,
        IReadOnlyList<Company> companies,
        IReadOnlyDictionary<string, int> stationIdsByKey,
        CapacityOptions capacity,
        DateTime nowUtc)
    {
        var random = new Random(day.DayNumber);
        var routes = SeedCatalog.Routes;
        var slots = SeedCatalog.DepartureSlots;
        var trips = new List<Trip>();

        for (var c = 0; c < companies.Count; c++)
        {
            var company = companies[c];
            var buses = company.Buses.OrderBy(b => b.Id).ToList();
            if (buses.Count == 0)
            {
                continue;
            }

            // Offsets chosen so a company never gets the same route twice (2c + 6 is never 0 mod 13 for c < 10).
            int[] routeIndexes = [c % routes.Count, (c * 3 + 6) % routes.Count];
            for (var r = 0; r < routeIndexes.Length; r++)
            {
                for (var direction = 0; direction < 2; direction++)
                {
                    var slot = slots[(c * 2 + r * 3 + direction * 5) % slots.Count];
                    var bus = buses[(r * 2 + direction) % buses.Count];
                    trips.Add(TripFactory.Create(
                        company.Id,
                        bus,
                        routes[routeIndexes[r]],
                        reversed: direction == 1,
                        IstanbulTime.ToUtc(day, slot),
                        stationIdsByKey,
                        capacity,
                        random,
                        nowUtc));
                }
            }
        }

        return trips;
    }

    private async Task<Dictionary<string, int>> LoadStationIdsAsync(CancellationToken ct)
    {
        var stations = await db.Stations
            .Select(s => new { s.Id, s.Name, District = s.District.Name, City = s.District.City.Name })
            .ToListAsync(ct);

        return SeedCatalog.Stations.ToDictionary(
            seed => seed.Key,
            seed => stations.Single(s => s.City == seed.City && s.District == seed.District && s.Name == seed.Name).Id);
    }
}
