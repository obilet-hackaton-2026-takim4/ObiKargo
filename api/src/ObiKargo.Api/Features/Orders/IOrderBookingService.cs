using ObiKargo.Api.Domain.Insurance;

namespace ObiKargo.Api.Features.Orders;

/// <summary>Everything needed to book a parcel. Already validated by the caller (controller or simulation).</summary>
/// <param name="CardLast4">Only the last four digits are ever stored. Null for simulated orders.</param>
/// <param name="IsSimulated">True for orders the simulation job creates on behalf of "other customers".</param>
/// <param name="ReceiverEmail">
/// Optional address of the receiver: when set, the confirmation e-mail goes there as well. Stored trimmed on the
/// order, so the shipment detail shows it.
/// </param>
/// <param name="Insurance">Insurance already resolved by <see cref="InsuranceCatalog.Resolve"/>; null or empty = none.</param>
public sealed record BookingRequest(
    int TripId,
    int FromStopId,
    int ToStopId,
    decimal Kg,
    decimal Desi,
    string? Description,
    string SenderFullName,
    string SenderPhone,
    string SenderEmail,
    string ReceiverFullName,
    string ReceiverPhone,
    string? CardLast4,
    bool IsSimulated = false,
    string? ReceiverEmail = null,
    IReadOnlyList<OrderInsuranceLine>? Insurance = null);

public enum BookingError
{
    None = 0,
    /// <summary>No trip with that id. Maps to 400 (validation, field tripId).</summary>
    TripNotFound = 1,
    /// <summary>A stop is not on the trip or the drop-off is not after the boarding stop. Maps to 400.</summary>
    InvalidStops = 2,
    /// <summary>The trip is no longer Scheduled or has already left the boarding stop. Maps to 409.</summary>
    TripNotBookable = 3,
    /// <summary>Not enough free kg or desi on some segment, even after one retry. Maps to 409 "Bu seferde yer kalmadı".</summary>
    NoCapacity = 4,
}

public sealed record BookingResult(OrderConfirmation? Confirmation, BookingError Error)
{
    public bool Succeeded => Error == BookingError.None && Confirmation is not null;

    public static BookingResult Success(OrderConfirmation confirmation) => new(confirmation, BookingError.None);

    public static BookingResult Failure(BookingError error) => new(null, error);
}

/// <summary>
/// The single place that books cargo capacity (A2). Used by <c>POST /api/public/orders</c> and by the simulation job.
/// In one transaction: re-checks capacity, adds kg/desi to every segment of the journey, writes Customer, Order (with a
/// copy of the tariff rates), Cargo, Payment (Charge, Succeeded) and the OrderCreated event. Retries once on a
/// <c>TripSegment.RowVersion</c> conflict. Writes nothing when it fails.
/// </summary>
public interface IOrderBookingService
{
    Task<BookingResult> BookAsync(BookingRequest request, CancellationToken ct = default);
}
