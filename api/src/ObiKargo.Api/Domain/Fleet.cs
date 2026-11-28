namespace ObiKargo.Api.Domain;

/// <summary>A bus company. All names are fictional (hackathon rule: no real company data).</summary>
public class Company
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public List<Bus> Buses { get; set; } = [];
    public List<Tariff> Tariffs { get; set; } = [];
}

public class BusModel
{
    public int Id { get; set; }
    public required string Brand { get; set; }
    public required string Model { get; set; }
    public int SeatCount { get; set; }
    /// <summary>Total luggage hold capacity by weight (passengers + cargo).</summary>
    public decimal LuggageCapacityKg { get; set; }
    /// <summary>Total luggage hold capacity by volume in desi (passengers + cargo).</summary>
    public decimal LuggageCapacityDesi { get; set; }
}

public class Bus
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int BusModelId { get; set; }
    public required string PlateNumber { get; set; }
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
    public BusModel BusModel { get; set; } = null!;
}

/// <summary>
/// A company's price list. Price = BaseFee + billable * PricePerUnit + billable * distanceKm * PricePerUnitKm,
/// where billable = max(kg, desi). See <see cref="Pricing.PriceCalculator"/>.
/// </summary>
public class Tariff
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public required string Name { get; set; }
    public decimal BaseFee { get; set; }
    public decimal PricePerUnit { get; set; }
    public decimal PricePerUnitKm { get; set; }
    public DateTime ValidFrom { get; set; }
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
}
