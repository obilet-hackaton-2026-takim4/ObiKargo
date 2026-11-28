namespace ObiKargo.Api.Domain;

/// <summary>Back-office user. CompanyId == null means site administrator scope (sees every company).</summary>
public class AdminUser
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string FullName { get; set; }
    public required string PasswordHash { get; set; }
    public int? CompanyId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public Company? Company { get; set; }
    public List<AdminUserRole> Roles { get; set; } = [];
}

public class Role
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>True for roles that only make sense without a company (site administrators).</summary>
    public bool IsSiteLevel { get; set; }

    public List<RolePermission> Permissions { get; set; } = [];
}

public class Permission
{
    public int Id { get; set; }
    /// <summary>Stable key such as "trips.manage". See <see cref="Permissions"/>.</summary>
    public required string Key { get; set; }
    public required string Description { get; set; }
}

public class RolePermission
{
    public int RoleId { get; set; }
    public int PermissionId { get; set; }

    public Role Role { get; set; } = null!;
    public Permission Permission { get; set; } = null!;
}

public class AdminUserRole
{
    public int AdminUserId { get; set; }
    public int RoleId { get; set; }

    public AdminUser AdminUser { get; set; } = null!;
    public Role Role { get; set; } = null!;
}

/// <summary>Permission keys. The admin React app mirrors this list in admin/src/auth/permissions.ts.</summary>
public static class Permissions
{
    public const string TripsView = "trips.view";
    public const string TripsManage = "trips.manage";
    public const string BusesManage = "buses.manage";
    public const string TariffsManage = "tariffs.manage";
    public const string ShipmentsView = "shipments.view";
    public const string ShipmentsMeasure = "shipments.measure";
    public const string ReportsView = "reports.view";
    public const string CompaniesManage = "companies.manage";
    public const string UsersManage = "users.manage";
    public const string TicketsView = "tickets.view";
    public const string TicketsManage = "tickets.manage";

    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        [TripsView] = "Seferleri görüntüleme",
        [TripsManage] = "Sefer ekleme ve düzenleme",
        [BusesManage] = "Otobüs yönetimi",
        [TariffsManage] = "Tarife yönetimi",
        [ShipmentsView] = "Kargo hareketlerini görüntüleme",
        [ShipmentsMeasure] = "Kargo kabul ve ölçüm girişi",
        [ReportsView] = "Satış ve işlem raporları",
        [CompaniesManage] = "Firma yönetimi",
        [UsersManage] = "Kullanıcı yönetimi",
        [TicketsView] = "Destek taleplerini görüntüleme",
        [TicketsManage] = "Destek taleplerini yanıtlama",
    };
}

public static class RoleNames
{
    public const string SiteAdmin = "SiteAdmin";
    public const string CompanyAdmin = "CompanyAdmin";
    public const string CompanyStaff = "CompanyStaff";
}
