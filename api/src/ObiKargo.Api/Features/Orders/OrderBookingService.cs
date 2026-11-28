namespace ObiKargo.Api.Features.Orders;

/// <inheritdoc />
public sealed class OrderBookingService : IOrderBookingService
{
    // TODO(A2): real booking. See docs/plan/A-cekirdek.md.
    public Task<BookingResult> BookAsync(BookingRequest request, CancellationToken ct = default) =>
        throw new NotImplementedException("A2 is not implemented yet.");
}
