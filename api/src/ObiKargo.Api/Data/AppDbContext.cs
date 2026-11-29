using Microsoft.EntityFrameworkCore;
using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Data;

/// <summary>
/// Single EF Core context. Schema changes go through ONE owner (workstream A) to avoid conflicting migrations;
/// see docs/plan/00-ortak.md.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<City> Cities => Set<City>();
    public DbSet<District> Districts => Set<District>();
    public DbSet<Station> Stations => Set<Station>();

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<BusModel> BusModels => Set<BusModel>();
    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<Tariff> Tariffs => Set<Tariff>();

    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<TripStop> TripStops => Set<TripStop>();
    public DbSet<TripSegment> TripSegments => Set<TripSegment>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Cargo> Cargos => Set<Cargo>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<ShipmentEvent> ShipmentEvents => Set<ShipmentEvent>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<AdminUserRole> AdminUserRoles => Set<AdminUserRole>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
        configurationBuilder.Properties<string>().HaveMaxLength(200);
        // Enums are stored by name so the database stays readable and reordering an enum cannot corrupt data.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
        // Every DateTime is UTC (CLAUDE.md rule 7). The database does not keep DateTimeKind, so mark values read back
        // as UTC; otherwise JSON would serialise them without the "Z" and clients would read them as local time.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<City>(e =>
        {
            e.HasIndex(x => x.PlateCode).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<District>(e =>
        {
            e.HasIndex(x => new { x.CityId, x.Name }).IsUnique();
            e.HasOne(x => x.City).WithMany(x => x.Districts).HasForeignKey(x => x.CityId);
        });

        b.Entity<Station>(e =>
        {
            e.HasIndex(x => new { x.DistrictId, x.Name }).IsUnique();
            e.HasOne(x => x.District).WithMany(x => x.Stations).HasForeignKey(x => x.DistrictId);
        });

        b.Entity<Company>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Phone).HasMaxLength(32);
        });

        b.Entity<BusModel>(e => e.HasIndex(x => new { x.Brand, x.Model }).IsUnique());

        b.Entity<Bus>(e =>
        {
            e.HasIndex(x => x.PlateNumber).IsUnique();
            e.Property(x => x.PlateNumber).HasMaxLength(16);
            e.HasOne(x => x.Company).WithMany(x => x.Buses).HasForeignKey(x => x.CompanyId);
            e.HasOne(x => x.BusModel).WithMany().HasForeignKey(x => x.BusModelId);
        });

        b.Entity<Tariff>(e =>
        {
            e.Property(x => x.PricePerUnitKm).HasPrecision(12, 4);
            e.HasIndex(x => new { x.CompanyId, x.IsActive });
            e.HasOne(x => x.Company).WithMany(x => x.Tariffs).HasForeignKey(x => x.CompanyId);
        });

        b.Entity<Trip>(e =>
        {
            e.HasIndex(x => x.DepartureAt);
            e.HasIndex(x => new { x.CompanyId, x.DepartureAt });
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId);
            e.HasOne(x => x.Bus).WithMany().HasForeignKey(x => x.BusId);
        });

        b.Entity<TripStop>(e =>
        {
            e.HasIndex(x => new { x.TripId, x.Sequence }).IsUnique();
            e.HasIndex(x => x.StationId);
            e.HasOne(x => x.Trip).WithMany(x => x.Stops).HasForeignKey(x => x.TripId);
            e.HasOne(x => x.Station).WithMany().HasForeignKey(x => x.StationId);
        });

        b.Entity<TripSegment>(e =>
        {
            e.HasIndex(x => new { x.TripId, x.Sequence }).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Trip).WithMany(x => x.Segments).HasForeignKey(x => x.TripId);
            e.HasOne(x => x.FromStop).WithMany().HasForeignKey(x => x.FromStopId);
            e.HasOne(x => x.ToStop).WithMany().HasForeignKey(x => x.ToStopId);
        });

        b.Entity<Customer>(e =>
        {
            e.Property(x => x.Phone).HasMaxLength(32);
            e.HasIndex(x => x.Email);
        });

        b.Entity<Order>(e =>
        {
            e.Property(x => x.TrackingNumber).HasMaxLength(20);
            e.HasIndex(x => x.TrackingNumber).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.CreatedAt });
            e.HasIndex(x => x.TripId);
            e.Property(x => x.ReceiverPhone).HasMaxLength(32);
            e.Property(x => x.ReceiverEmail).HasMaxLength(254);
            // The only enum stored as a number (see the type for why) instead of the by-name convention above.
            e.Property(x => x.ConfirmationEmailStatus).HasConversion<byte>();
            e.Property(x => x.TariffPricePerUnitKm).HasPrecision(12, 4);
            e.Property(x => x.ExtrasJson).HasColumnType("nvarchar(max)");
            e.HasOne(x => x.Customer).WithMany(x => x.Orders).HasForeignKey(x => x.CustomerId);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId);
            e.HasOne(x => x.Trip).WithMany().HasForeignKey(x => x.TripId);
            e.HasOne(x => x.FromStop).WithMany().HasForeignKey(x => x.FromStopId);
            e.HasOne(x => x.ToStop).WithMany().HasForeignKey(x => x.ToStopId);
        });

        b.Entity<Cargo>(e =>
        {
            e.ToTable("Cargos");
            e.HasIndex(x => x.OrderId).IsUnique();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasOne(x => x.Order).WithOne(x => x.Cargo).HasForeignKey<Cargo>(x => x.OrderId);
            e.HasOne(x => x.MeasuredByAdminUser).WithMany().HasForeignKey(x => x.MeasuredByAdminUserId);
        });

        b.Entity<Payment>(e =>
        {
            e.Property(x => x.CardLast4).HasMaxLength(4);
            e.HasOne(x => x.Order).WithMany(x => x.Payments).HasForeignKey(x => x.OrderId);
        });

        b.Entity<ShipmentEvent>(e =>
        {
            e.HasIndex(x => new { x.OrderId, x.OccurredAt });
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne(x => x.Order).WithMany(x => x.Events).HasForeignKey(x => x.OrderId);
            e.HasOne(x => x.Station).WithMany().HasForeignKey(x => x.StationId);
        });

        b.Entity<SupportTicket>(e =>
        {
            e.Property(x => x.TicketNumber).HasMaxLength(20);
            e.HasIndex(x => x.TicketNumber).IsUnique();
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.Property(x => x.Phone).HasMaxLength(32);
            e.Property(x => x.TrackingNumber).HasMaxLength(20);
            e.Property(x => x.Message).HasMaxLength(4000);
            e.Property(x => x.ResolutionNote).HasMaxLength(4000);
            e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId);
        });

        b.Entity<AdminUser>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId);
        });

        b.Entity<Role>(e => e.HasIndex(x => x.Name).IsUnique());

        b.Entity<Permission>(e => e.HasIndex(x => x.Key).IsUnique());

        b.Entity<RolePermission>(e =>
        {
            e.HasKey(x => new { x.RoleId, x.PermissionId });
            e.HasOne(x => x.Role).WithMany(x => x.Permissions).HasForeignKey(x => x.RoleId);
            e.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId);
        });

        b.Entity<AdminUserRole>(e =>
        {
            e.HasKey(x => new { x.AdminUserId, x.RoleId });
            e.HasOne(x => x.AdminUser).WithMany(x => x.Roles).HasForeignKey(x => x.AdminUserId);
            e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId);
        });

        // SQL Server rejects multiple cascade paths (Trip -> Stops -> Segments, Order -> Stops ...).
        // Nothing in this app hard-deletes parents, so every relationship is NO ACTION.
        foreach (var foreignKey in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
