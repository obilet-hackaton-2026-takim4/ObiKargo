using System.ComponentModel.DataAnnotations;
using ObiKargo.Api.Domain;
using ObiKargo.Api.Domain.Insurance;

namespace ObiKargo.Api.Features.Orders;

/// <summary>
/// <see cref="EmailAddressAttribute"/> for an optional address: an empty or blank value counts as "not given".
/// <see cref="EmailAddressAttribute"/> is sealed and rejects an empty string, which is what a client sends for an
/// optional field it left unfilled.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class OptionalEmailAddressAttribute : ValidationAttribute
{
    private static readonly EmailAddressAttribute Validator = new();

    public OptionalEmailAddressAttribute()
    {
        // The text TurkishValidationMessages gives EmailAddressAttribute; an own message is left alone there.
        ErrorMessage = "{0} geçerli bir e-posta adresi değil.";
    }

    public override bool IsValid(object? value) =>
        value is not string text || string.IsNullOrWhiteSpace(text) || Validator.IsValid(text);
}

public sealed class CargoInput
{
    [Range(0, 1000)]
    public decimal Kg { get; set; }

    [Range(0, 1000)]
    public decimal Desi { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }
}

public sealed class SenderInput
{
    [Required, MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(32)]
    public string Phone { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(200)]
    public string Email { get; set; } = string.Empty;
}

public sealed class ReceiverInput
{
    [Required, MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(32)]
    public string Phone { get; set; } = string.Empty;

    /// <summary>Optional. When given, the confirmation e-mail goes to the receiver as well as to the sender (A6).</summary>
    [OptionalEmailAddress, MaxLength(200)]
    public string? Email { get; set; }
}

/// <summary>Dummy card form. Nothing is sent to a payment provider and only the last four digits are stored.</summary>
public sealed class PaymentInput
{
    [Required, MaxLength(200)]
    public string CardHolder { get; set; } = string.Empty;

    [Required, MinLength(12), MaxLength(23)]
    public string CardNumber { get; set; } = string.Empty;

    /// <summary>MM/YY</summary>
    [Required, RegularExpression(@"^(0[1-9]|1[0-2])\/\d{2}$")]
    public string Expiry { get; set; } = string.Empty;

    [Required, RegularExpression(@"^\d{3,4}$")]
    public string Cvv { get; set; } = string.Empty;
}

/// <summary>Legal acceptances. All four must be true; the API rejects the order otherwise.</summary>
public sealed class AcceptancesInput
{
    public bool Kvkk { get; set; }
    public bool DistanceSales { get; set; }
    public bool CargoTerms { get; set; }
    /// <summary>An extra charge or a refund applies when the measured kg/desi differ from the declared ones.</summary>
    public bool MeasurementDifference { get; set; }
}

public sealed class CreateOrderRequest
{
    [Range(1, int.MaxValue)]
    public int TripId { get; set; }

    [Range(1, int.MaxValue)]
    public int FromStopId { get; set; }

    [Range(1, int.MaxValue)]
    public int ToStopId { get; set; }

    [Required]
    public CargoInput Cargo { get; set; } = new();

    [Required]
    public SenderInput Sender { get; set; } = new();

    [Required]
    public ReceiverInput Receiver { get; set; } = new();

    [Required]
    public PaymentInput Payment { get; set; } = new();

    [Required]
    public AcceptancesInput Acceptances { get; set; } = new();

    /// <summary>
    /// Optional insurance codes from <c>GET /api/public/insurance-options</c>, e.g. ["cancellation", "damage"].
    /// Each fee is added to the price. An unknown code is a 400 (field <c>insurance</c>).
    /// </summary>
    [MaxLength(10)]
    public List<string>? Insurance { get; set; }
}

/// <param name="TotalPrice">Charged amount: cargo price plus <paramref name="InsuranceFee"/>.</param>
/// <param name="CargoPrice">Price of the cargo itself, from the declared kg/desi.</param>
/// <param name="Insurance">Insurance bought with the order; empty when none.</param>
/// <param name="EmailStatus">Outcome of the confirmation e-mail: notAttempted, sent or failed.</param>
public sealed record OrderConfirmation(
    int OrderId,
    string TrackingNumber,
    decimal TotalPrice,
    string Currency,
    string Status,
    decimal CargoPrice,
    decimal InsuranceFee,
    IReadOnlyList<OrderInsuranceLine> Insurance,
    string EmailStatus);

/// <summary>The contract's names for <see cref="ConfirmationEmailStatus"/>: notAttempted, sent, failed.</summary>
public static class ConfirmationEmailStatusTexts
{
    public static string ToText(ConfirmationEmailStatus status) => status switch
    {
        ConfirmationEmailStatus.Sent => "sent",
        ConfirmationEmailStatus.Failed => "failed",
        _ => "notAttempted",
    };
}
