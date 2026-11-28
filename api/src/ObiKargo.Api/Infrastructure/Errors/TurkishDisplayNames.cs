using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ObiKargo.Api.Infrastructure.Errors;

/// <summary>
/// Turkish names for request fields, used as <c>{0}</c> in the validation messages of
/// <see cref="TurkishValidationMessages"/>. Without it a message reads "FullName alanı zorunludur.", which a customer
/// cannot make sense of. The map goes by property name, so every request type gets it; a property with its own
/// <c>[Display(Name = ...)]</c> keeps that name, and an unmapped one keeps its C# name.
/// </summary>
public sealed class TurkishDisplayNames : IDisplayMetadataProvider
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["FullName"] = "Ad soyad",
        ["Name"] = "Ad",
        ["Email"] = "E-posta",
        ["Phone"] = "Telefon",
        ["Password"] = "Parola",
        ["NewPassword"] = "Yeni parola",
        ["CardHolder"] = "Kart üzerindeki isim",
        ["CardNumber"] = "Kart numarası",
        ["Expiry"] = "Son kullanma tarihi",
        ["Cvv"] = "CVV",
        ["Description"] = "Açıklama",
        ["Kg"] = "Kg",
        ["Desi"] = "Desi",
        ["ActualKg"] = "Gerçek kg",
        ["ActualDesi"] = "Gerçek desi",
        ["TripId"] = "Sefer",
        ["FromStopId"] = "Kalkış durağı",
        ["ToStopId"] = "Varış durağı",
        ["FromCityId"] = "Çıkış şehri",
        ["ToCityId"] = "Varış şehri",
        ["Date"] = "Tarih",
        ["Subject"] = "Konu",
        ["Message"] = "Mesaj",
        ["Messages"] = "Mesajlar",
        ["Content"] = "Mesaj",
        ["TrackingNumber"] = "Takip numarası",
        ["SessionId"] = "Oturum",
        ["ResolutionNote"] = "Çözüm notu",
        ["PlateNumber"] = "Plaka",
        ["BusId"] = "Otobüs",
        ["BusModelId"] = "Otobüs modeli",
        ["StationId"] = "İstasyon",
        ["Stops"] = "Duraklar",
        ["DistanceFromStartKm"] = "Başlangıca uzaklık (km)",
        ["BaseFee"] = "Taban ücret",
        ["PricePerUnit"] = "Birim fiyat",
        ["PricePerUnitKm"] = "Km başına birim fiyat",
        ["Role"] = "Rol",
        ["Roles"] = "Roller",
        ["Status"] = "Durum",
        ["IsActive"] = "Aktiflik",
        ["Insurance"] = "Sigorta",
    };

    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if (context.Key.MetadataKind != ModelMetadataKind.Property
            || context.DisplayMetadata.DisplayName is not null
            || context.Key.Name is not { } name
            || !Names.TryGetValue(name, out var turkish))
        {
            return;
        }

        context.DisplayMetadata.DisplayName = () => turkish;
    }
}
