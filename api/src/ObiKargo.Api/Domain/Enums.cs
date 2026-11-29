namespace ObiKargo.Api.Domain;

public enum TripStatus
{
    Scheduled = 0,
    Departed = 1,
    Completed = 2,
    Cancelled = 3,
}

/// <summary>Lifecycle of a cargo order. Values are persisted as strings; do not rename.</summary>
public enum OrderStatus
{
    /// <summary>Paid online, waiting for the sender to bring the parcel to the departure station.</summary>
    Paid = 0,
    /// <summary>Company accepted the parcel at the station and entered the real measurement.</summary>
    Accepted = 1,
    /// <summary>Loaded on the bus, trip has departed.</summary>
    InTransit = 2,
    /// <summary>Arrived at the destination station, waiting for the receiver.</summary>
    ReadyForPickup = 3,
    Delivered = 4,
    Cancelled = 5,
}

public enum PaymentType
{
    /// <summary>Initial payment at checkout.</summary>
    Charge = 0,
    /// <summary>Real measurement was higher than declared.</summary>
    ExtraCharge = 1,
    /// <summary>Real measurement was lower than declared (dummy refund to the card).</summary>
    Refund = 2,
}

public enum PaymentStatus
{
    Succeeded = 0,
    Pending = 1,
    Failed = 2,
}

/// <summary>
/// Outcome of the confirmation e-mail tried right after booking. Stored as a byte on the order (the one enum not
/// persisted by name): a machine flag with fixed values, not a label anyone reads from the database.
/// </summary>
public enum ConfirmationEmailStatus
{
    /// <summary>No copy went out: simulated order, no address to write to, or no configured e-mail sender.</summary>
    NotAttempted = 0,
    /// <summary>Every copy the order called for was delivered by a configured sender.</summary>
    Sent = 1,
    /// <summary>A copy was attempted but the sender rejected it.</summary>
    Failed = 2,
}

public enum ShipmentEventType
{
    OrderCreated = 0,
    AcceptedAtStation = 1,
    LoadedOnBus = 2,
    DepartedStop = 3,
    ArrivedAtStop = 4,
    ReadyForPickup = 5,
    Delivered = 6,
    Cancelled = 7,
}

public enum TicketStatus
{
    Open = 0,
    InProgress = 1,
    Resolved = 2,
}

public enum TicketSource
{
    Chat = 0,
    ContactForm = 1,
}
