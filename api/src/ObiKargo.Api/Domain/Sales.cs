namespace ObiKargo.Api.Domain;

/// <summary>Guest sender. There is no customer login; an order is found by its tracking number.</summary>
public class Customer
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public required string Email { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<Order> Orders { get; set; } = [];
}

public class Order
{
    public int Id { get; set; }
    public required string TrackingNumber { get; set; }
    public int CustomerId { get; set; }
    public int CompanyId { get; set; }
    public int TripId { get; set; }
    public int FromStopId { get; set; }
    public int ToStopId { get; set; }
    public OrderStatus Status { get; set; }

    public required string ReceiverFullName { get; set; }
    public required string ReceiverPhone { get; set; }
    public string? ReceiverEmail { get; set; }

    /// <summary>Given at checkout; the receiver's copy of the confirmation e-mail goes here too.</summary>
    public ConfirmationEmailStatus ConfirmationEmailStatus { get; set; }

    /// <summary>Price charged at checkout from the declared kg/desi.</summary>
    public decimal DeclaredPrice { get; set; }
    /// <summary>Current total: declared price until measured, then the price of the real measurement.</summary>
    public decimal TotalPrice { get; set; }

    // Copy of the tariff at purchase time; the re-calculation after measurement must use these, not the live tariff.
    public decimal TariffBaseFee { get; set; }
    public decimal TariffPricePerUnit { get; set; }
    public decimal TariffPricePerUnitKm { get; set; }
    public int DistanceKm { get; set; }

    public DateTime KvkkAcceptedAt { get; set; }
    public DateTime TermsAcceptedAt { get; set; }

    /// <summary>Reserved for upsells such as insurance ("time permitting" scope). JSON, null for now.</summary>
    public string? ExtrasJson { get; set; }

    /// <summary>True when created by the simulation job; reports can filter on it.</summary>
    public bool IsSimulated { get; set; }
    public DateTime CreatedAt { get; set; }

    public Customer Customer { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public Trip Trip { get; set; } = null!;
    public TripStop FromStop { get; set; } = null!;
    public TripStop ToStop { get; set; } = null!;
    public Cargo Cargo { get; set; } = null!;
    public List<Payment> Payments { get; set; } = [];
    public List<ShipmentEvent> Events { get; set; } = [];
}

public class Cargo
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string? Description { get; set; }
    public decimal DeclaredKg { get; set; }
    public decimal DeclaredDesi { get; set; }
    /// <summary>Entered by the company when the parcel is handed over. Null until then.</summary>
    public decimal? ActualKg { get; set; }
    public decimal? ActualDesi { get; set; }
    /// <summary>Actual price minus declared price. Positive = extra charge, negative = refund.</summary>
    public decimal? PriceDifference { get; set; }
    public DateTime? MeasuredAt { get; set; }
    public int? MeasuredByAdminUserId { get; set; }

    public Order Order { get; set; } = null!;
    public AdminUser? MeasuredByAdminUser { get; set; }
}

/// <summary>Dummy payment record. No real payment provider is integrated.</summary>
public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public PaymentType Type { get; set; }
    public PaymentStatus Status { get; set; }
    /// <summary>Always positive; the direction is given by <see cref="Type"/>.</summary>
    public decimal Amount { get; set; }
    public string? CardLast4 { get; set; }
    public DateTime CreatedAt { get; set; }

    public Order Order { get; set; } = null!;
}

public class ShipmentEvent
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public ShipmentEventType Type { get; set; }
    /// <summary>Where it happened; gives the city and district shown on the tracking page.</summary>
    public int? StationId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? Note { get; set; }

    public Order Order { get; set; } = null!;
    public Station? Station { get; set; }
}

public class SupportTicket
{
    public int Id { get; set; }
    public required string TicketNumber { get; set; }
    public TicketSource Source { get; set; }
    public TicketStatus Status { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public string? Phone { get; set; }
    public string? TrackingNumber { get; set; }
    /// <summary>Set when the tracking number resolves to an order.</summary>
    public int? OrderId { get; set; }
    /// <summary>Company of the related order; null tickets are visible to site admins only.</summary>
    public int? CompanyId { get; set; }
    public required string Subject { get; set; }
    public required string Message { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public Order? Order { get; set; }
    public Company? Company { get; set; }
}
