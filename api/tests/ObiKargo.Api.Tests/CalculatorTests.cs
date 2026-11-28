using ObiKargo.Api.Domain.Capacity;
using ObiKargo.Api.Domain.Pricing;

namespace ObiKargo.Api.Tests;

public class CapacityCalculatorTests
{
    private static readonly CapacityOptions Options = new() { PassengerLuggageKg = 25m, PassengerLuggageDesi = 30m };

    [Fact]
    public void Free_capacity_subtracts_passenger_allowance_and_booked_cargo()
    {
        var free = CapacityCalculator.FreeOnSegment(2400m, 3300m, new SegmentLoad(SoldSeats: 40, CargoKg: 100m, CargoDesi: 200m), Options);

        Assert.Equal(2400m - 40 * 25m - 100m, free.Kg);
        Assert.Equal(3300m - 40 * 30m - 200m, free.Desi);
    }

    [Fact]
    public void Free_capacity_never_goes_below_zero()
    {
        var free = CapacityCalculator.FreeOnSegment(1000m, 1000m, new SegmentLoad(50, 0m, 0m), Options);

        Assert.Equal(0m, free.Kg);
        Assert.Equal(0m, free.Desi);
    }

    [Fact]
    public void Journey_capacity_is_the_tightest_segment_for_kg_and_desi_independently()
    {
        SegmentLoad[] segments =
        [
            new(10, 0m, 900m),   // kg roomy, desi tight
            new(40, 500m, 0m),   // kg tight, desi roomy
            new(20, 0m, 0m),
        ];

        var free = CapacityCalculator.FreeOnJourney(2000m, 3000m, segments, Options);

        Assert.Equal(2000m - 40 * 25m - 500m, free.Kg);
        Assert.Equal(3000m - 10 * 30m - 900m, free.Desi);
        Assert.True(free.CanFit(500m, 1800m));
        Assert.False(free.CanFit(501m, 10m));
        Assert.False(free.CanFit(10m, 1801m));
    }

    [Fact]
    public void A_parcel_leaving_at_an_intermediate_stop_does_not_use_later_segments()
    {
        // Istanbul -> Bolu -> Ankara. The second leg is full, the first is not.
        SegmentLoad firstLeg = new(10, 0m, 0m);
        SegmentLoad secondLeg = new(46, 1250m, 1920m);

        var istanbulToBolu = CapacityCalculator.FreeOnJourney(2400m, 3300m, [firstLeg], Options);
        var istanbulToAnkara = CapacityCalculator.FreeOnJourney(2400m, 3300m, [firstLeg, secondLeg], Options);

        Assert.True(istanbulToBolu.CanFit(50m, 50m));
        Assert.False(istanbulToAnkara.CanFit(50m, 50m));
    }

    [Fact]
    public void Journey_without_segments_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => CapacityCalculator.FreeOnJourney(1m, 1m, [], Options));
    }
}

public class PriceCalculatorTests
{
    private static readonly TariffRates Rates = new(BaseFee: 60m, PricePerUnit: 4.5m, PricePerUnitKm: 0.012m);

    [Theory]
    [InlineData(12, 18, 18)]
    [InlineData(20, 5, 20)]
    [InlineData(0, 7, 7)]
    public void Billable_units_is_the_larger_of_kg_and_desi(decimal kg, decimal desi, decimal expected)
    {
        Assert.Equal(expected, PriceCalculator.BillableUnits(kg, desi));
    }

    [Fact]
    public void Price_is_base_fee_plus_unit_price_plus_distance_component()
    {
        // 60 + 18 * 4.5 + 18 * 450 * 0.012 = 60 + 81 + 97.2
        Assert.Equal(238.20m, PriceCalculator.Calculate(Rates, kg: 12m, desi: 18m, distanceKm: 450));
    }

    [Fact]
    public void Price_is_rounded_to_two_decimals()
    {
        var price = PriceCalculator.Calculate(new TariffRates(0m, 0.333m, 0m), kg: 1m, desi: 0m, distanceKm: 0);

        Assert.Equal(0.33m, price);
    }

    [Fact]
    public void Empty_parcel_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => PriceCalculator.Calculate(Rates, 0m, 0m, 100));
    }

    [Fact]
    public void Heavier_than_declared_is_an_extra_charge()
    {
        var settlement = PriceCalculator.Settle(Rates, declaredKg: 5m, declaredDesi: 9m, actualKg: 14m, actualDesi: 9m, distanceKm: 260);

        Assert.Equal(SettlementKind.ExtraCharge, settlement.Kind);
        Assert.True(settlement.Difference > 0m);
        Assert.Equal(settlement.ActualPrice - settlement.DeclaredPrice, settlement.Difference);
    }

    [Fact]
    public void Lighter_than_declared_is_a_refund()
    {
        var settlement = PriceCalculator.Settle(Rates, declaredKg: 20m, declaredDesi: 30m, actualKg: 20m, actualDesi: 22m, distanceKm: 260);

        Assert.Equal(SettlementKind.Refund, settlement.Kind);
        Assert.True(settlement.Difference < 0m);
    }

    [Fact]
    public void A_change_that_does_not_move_the_billable_unit_settles_to_nothing()
    {
        // Desi drives the price both times; kg changed but stays below it.
        var settlement = PriceCalculator.Settle(Rates, declaredKg: 5m, declaredDesi: 18m, actualKg: 9m, actualDesi: 18m, distanceKm: 260);

        Assert.Equal(SettlementKind.None, settlement.Kind);
        Assert.Equal(0m, settlement.Difference);
    }
}
