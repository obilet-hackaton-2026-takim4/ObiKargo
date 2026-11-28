using System.ComponentModel.DataAnnotations;

namespace ObiKargo.Api.Features.Orders;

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

/// <summary>Legal acceptances. All three must be true; the API rejects the order otherwise.</summary>
public sealed class AcceptancesInput
{
    public bool Kvkk { get; set; }
    public bool DistanceSales { get; set; }
    /// <summary>Includes the rule that a difference between declared and measured kg/desi is charged or refunded.</summary>
    public bool CargoTerms { get; set; }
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
}

public sealed record OrderConfirmation(
    int OrderId,
    string TrackingNumber,
    decimal TotalPrice,
    string Currency,
    string Status);
