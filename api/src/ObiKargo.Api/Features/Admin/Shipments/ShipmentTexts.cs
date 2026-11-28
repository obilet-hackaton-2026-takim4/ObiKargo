using ObiKargo.Api.Domain;

namespace ObiKargo.Api.Features.Admin.Shipments;

/// <summary>
/// Turkish labels shown on the shipment screens.
/// TODO(C): workstream A is adding the same labels under Features/Tracking (PR #37). Once it lands, merge the two
/// so the admin detail and the public tracking page cannot drift apart.
/// </summary>
internal static class ShipmentTexts
{
    public static string StatusText(OrderStatus status) => status switch
    {
        OrderStatus.Paid => "Teslim bekleniyor",
        OrderStatus.Accepted => "Teslim alındı",
        OrderStatus.InTransit => "Yolda",
        OrderStatus.ReadyForPickup => "Teslime hazır",
        OrderStatus.Delivered => "Teslim edildi",
        OrderStatus.Cancelled => "İptal edildi",
        _ => status.ToString(),
    };

    public static string EventTitle(ShipmentEventType type) => type switch
    {
        ShipmentEventType.OrderCreated => "Sipariş oluşturuldu",
        ShipmentEventType.AcceptedAtStation => "Kargo teslim alındı",
        ShipmentEventType.LoadedOnBus => "Otobüse yüklendi",
        ShipmentEventType.DepartedStop => "Yola çıktı",
        ShipmentEventType.ArrivedAtStop => "Ara durağa ulaştı",
        ShipmentEventType.ReadyForPickup => "Teslime hazır",
        ShipmentEventType.Delivered => "Teslim edildi",
        ShipmentEventType.Cancelled => "İptal edildi",
        _ => type.ToString(),
    };

    /// <summary>Accepts only enum names (case-insensitive), not numeric values, because the contract says "OrderStatus name".</summary>
    public static bool TryParseStatus(string value, out OrderStatus status)
    {
        var trimmed = value.Trim();
        foreach (var name in Enum.GetNames<OrderStatus>())
        {
            if (string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                status = Enum.Parse<OrderStatus>(name);
                return true;
            }
        }

        status = default;
        return false;
    }
}
