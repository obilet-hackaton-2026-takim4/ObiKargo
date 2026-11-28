using Microsoft.AspNetCore.Mvc;
using ObiKargo.Api.Features.Shared;

namespace ObiKargo.Api.Features.Orders;

/// <summary>Checkout for the customer funnel. Owner: workstream A.</summary>
[ApiController]
[Route("api/public/orders")]
[Tags("Public - Orders")]
public sealed class OrdersController : ControllerBase
{
    /// <summary>
    /// Books capacity on every segment of the journey, takes the dummy payment and returns the tracking number.
    /// 409 when the trip no longer has room (someone else booked in the meantime).
    /// </summary>
    [HttpPost]
    [ProducesResponseType<OrderConfirmation>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public ActionResult<OrderConfirmation> Create([FromBody] CreateOrderRequest request)
    {
        if (request.Cargo.Kg <= 0 && request.Cargo.Desi <= 0)
        {
            ModelState.AddModelError("cargo.kg", "Kg veya desi değerlerinden en az biri sıfırdan büyük olmalıdır.");
        }
        if (!request.Acceptances.Kvkk || !request.Acceptances.DistanceSales || !request.Acceptances.CargoTerms)
        {
            ModelState.AddModelError("acceptances", "Devam etmek için tüm sözleşme ve bilgilendirmeleri onaylamalısınız.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        // TODO(A): real booking in ONE transaction: re-check capacity, add kg/desi to each TripSegment (RowVersion guards
        // against the simulation job), create Customer/Order/Cargo/Payment/ShipmentEvent, copy the tariff rates onto the order,
        // then send the confirmation e-mail through IEmailSender (workstream C). See docs/plan/A-cekirdek.md.
        var confirmation = SampleData.OrderConfirmation();
        return Created($"/api/public/tracking/{confirmation.TrackingNumber}", confirmation);
    }
}
