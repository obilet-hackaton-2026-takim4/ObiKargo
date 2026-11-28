using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Tracking;

/// <summary>
/// Turkish labels for order statuses and shipment events. One table for the tracking page, the support chat and the
/// admin panel (workstream C can use it for <c>StatusText</c> too).
/// </summary>
public static class TrackingTexts
{
    public static string Status(OrderStatus status) => status switch
    {
        OrderStatus.Paid => "Teslim bekleniyor",
        OrderStatus.Accepted => "Teslim alındı",
        OrderStatus.InTransit => "Yolda",
        OrderStatus.ReadyForPickup => "Teslime hazır",
        OrderStatus.Delivered => "Teslim edildi",
        OrderStatus.Cancelled => "İptal edildi",
        _ => status.ToString(),
    };

    /// <param name="isDropOffStation">
    /// For <see cref="ShipmentEventType.ArrivedAtStop"/>: whether the stop is the order's drop-off station
    /// ("Varış durağına ulaştı") or an intermediate one ("Ara durağa ulaştı"). Null gives the neutral label.
    /// </param>
    public static string EventTitle(ShipmentEventType type, bool? isDropOffStation = null) => type switch
    {
        ShipmentEventType.ArrivedAtStop when isDropOffStation == true => "Varış durağına ulaştı",
        ShipmentEventType.ArrivedAtStop when isDropOffStation == false => "Ara durağa ulaştı",
        ShipmentEventType.OrderCreated => "Sipariş oluşturuldu",
        ShipmentEventType.AcceptedAtStation => "Kargo teslim alındı",
        ShipmentEventType.LoadedOnBus => "Otobüse yüklendi",
        ShipmentEventType.DepartedStop => "Yola çıktı",
        ShipmentEventType.ArrivedAtStop => "Durağa ulaştı",
        ShipmentEventType.ReadyForPickup => "Teslime hazır",
        ShipmentEventType.Delivered => "Teslim edildi",
        ShipmentEventType.Cancelled => "İptal edildi",
        _ => type.ToString(),
    };
}
