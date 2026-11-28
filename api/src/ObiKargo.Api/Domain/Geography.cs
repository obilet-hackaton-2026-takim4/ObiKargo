namespace ObiKargo.Api.Domain;

public class City
{
    public int Id { get; set; }
    /// <summary>Licence plate code, 1-81.</summary>
    public int PlateCode { get; set; }
    public required string Name { get; set; }

    public List<District> Districts { get; set; } = [];
}

public class District
{
    public int Id { get; set; }
    public int CityId { get; set; }
    public required string Name { get; set; }

    public City City { get; set; } = null!;
    public List<Station> Stations { get; set; } = [];
}

/// <summary>A bus terminal or stop where cargo can be dropped off and picked up.</summary>
public class Station
{
    public int Id { get; set; }
    public int DistrictId { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;

    public District District { get; set; } = null!;
}
