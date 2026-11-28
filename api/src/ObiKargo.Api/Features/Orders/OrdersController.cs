using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Domain.Insurance;

namespace ObiKargo.Api.Features.Orders;

/// <summary>Checkout for the customer funnel. Owner: workstream A.</summary>
[ApiController]
[Route("api/public/orders")]
[Tags("Public - Orders")]
public sealed class OrdersController(IOrderBookingService booking) : ControllerBase
{
    /// <summary>
    /// Books capacity on every segment of the journey, takes the dummy payment and returns the tracking number.
    /// 409 when the trip no longer has room (someone else booked in the meantime).
    /// </summary>
    [HttpPost]
    [ProducesResponseType<OrderConfirmation>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderConfirmation>> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        if (request.Cargo.Kg <= 0 && request.Cargo.Desi <= 0)
        {
            ModelState.AddModelError("cargo.kg", "Kg veya desi değerlerinden en az biri sıfırdan büyük olmalıdır.");
        }
        if (!request.Acceptances.Kvkk || !request.Acceptances.DistanceSales || !request.Acceptances.CargoTerms
            || !request.Acceptances.MeasurementDifference)
        {
            ModelState.AddModelError("acceptances", "Devam etmek için tüm sözleşme ve bilgilendirmeleri onaylamalısınız.");
        }

        // The card number is only checked for shape and reduced to its last four digits; it is never stored or logged.
        var cardDigits = CardDigits(request.Payment.CardNumber);
        if (cardDigits is null)
        {
            ModelState.AddModelError("payment.cardNumber", "Kart numarası 12 ile 19 hane arasında olmalı ve yalnızca rakam içermelidir.");
        }
        var insurance = InsuranceCatalog.Resolve(request.Insurance);
        if (insurance is null)
        {
            ModelState.AddModelError("insurance", "Seçilen sigorta seçeneklerinden biri geçerli değil.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var result = await booking.BookAsync(
            new BookingRequest(
                request.TripId,
                request.FromStopId,
                request.ToStopId,
                request.Cargo.Kg,
                request.Cargo.Desi,
                string.IsNullOrWhiteSpace(request.Cargo.Description) ? null : request.Cargo.Description.Trim(),
                request.Sender.FullName.Trim(),
                request.Sender.Phone.Trim(),
                request.Sender.Email.Trim(),
                request.Receiver.FullName.Trim(),
                request.Receiver.Phone.Trim(),
                cardDigits![^4..],
                ReceiverEmail: string.IsNullOrWhiteSpace(request.Receiver.Email) ? null : request.Receiver.Email.Trim(),
                Insurance: insurance),
            ct);

        switch (result.Error)
        {
            case BookingError.None when result.Confirmation is { } confirmation:
                return Created($"/api/public/tracking/{confirmation.TrackingNumber}", confirmation);
            case BookingError.TripNotFound:
                ModelState.AddModelError("tripId", "Sefer bulunamadı.");
                return ValidationProblem(ModelState);
            case BookingError.InvalidStops:
                ModelState.AddModelError("toStopId", "Varış durağı, seferde kalkış durağından sonra gelmelidir.");
                return ValidationProblem(ModelState);
            case BookingError.TripNotBookable:
                return Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Bu sefer artık satışta değil",
                    detail: "Sefer kalktı ya da satışa kapandı. Lütfen başka bir sefer seçin.");
            case BookingError.NoCapacity:
                return Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Bu seferde yer kalmadı",
                    detail: "Gönderiniz bu seferin boş bagaj kapasitesine sığmıyor. Lütfen başka bir sefer seçin.");
            default:
                throw new InvalidOperationException($"Unexpected booking result {result.Error}.");
        }
    }

    /// <summary>The card number's digits when it has only digits, spaces and dashes and 12 to 19 digits; otherwise null.</summary>
    private static string? CardDigits(string cardNumber)
    {
        if (string.IsNullOrEmpty(cardNumber) || !cardNumber.All(c => char.IsAsciiDigit(c) || c is ' ' or '-'))
        {
            return null;
        }

        var digits = string.Concat(cardNumber.Where(char.IsAsciiDigit));
        return digits.Length is >= 12 and <= 19 ? digits : null;
    }
}
