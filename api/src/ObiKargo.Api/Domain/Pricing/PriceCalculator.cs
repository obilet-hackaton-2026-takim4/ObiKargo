namespace ObiKargo.Api.Domain.Pricing;

public readonly record struct TariffRates(decimal BaseFee, decimal PricePerUnit, decimal PricePerUnitKm);

public enum SettlementKind
{
    None = 0,
    ExtraCharge = 1,
    Refund = 2,
}

/// <param name="Difference">Actual price minus declared price. Positive = customer owes, negative = refund.</param>
public readonly record struct PriceSettlement(decimal DeclaredPrice, decimal ActualPrice, decimal Difference, SettlementKind Kind);

/// <summary>
/// The one pricing rule of the project:
/// billable = max(kg, desi); price = BaseFee + billable * PricePerUnit + billable * distanceKm * PricePerUnitKm.
/// Orders keep a copy of the rates used at checkout, and the settlement after the real measurement uses that copy.
/// </summary>
public static class PriceCalculator
{
    public static decimal BillableUnits(decimal kg, decimal desi) => Math.Max(kg, desi);

    public static decimal Calculate(TariffRates rates, decimal kg, decimal desi, int distanceKm)
    {
        if (kg <= 0m && desi <= 0m)
        {
            throw new ArgumentException("Either kg or desi must be greater than zero.");
        }

        var billable = BillableUnits(kg, desi);
        var price = rates.BaseFee + billable * rates.PricePerUnit + billable * distanceKm * rates.PricePerUnitKm;
        return Math.Round(price, 2, MidpointRounding.AwayFromZero);
    }

    public static PriceSettlement Settle(
        TariffRates rates,
        decimal declaredKg,
        decimal declaredDesi,
        decimal actualKg,
        decimal actualDesi,
        int distanceKm)
    {
        var declared = Calculate(rates, declaredKg, declaredDesi, distanceKm);
        var actual = Calculate(rates, actualKg, actualDesi, distanceKm);
        var difference = actual - declared;
        var kind = difference switch
        {
            > 0m => SettlementKind.ExtraCharge,
            < 0m => SettlementKind.Refund,
            _ => SettlementKind.None,
        };
        return new PriceSettlement(declared, actual, difference, kind);
    }
}
