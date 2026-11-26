using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Vehicles;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Fuelings;

public sealed class FuelingDomainTests
{
    private static readonly CurrencyCode Czk = CurrencyCode.Create("CZK").Value;
    private static readonly DateTimeOffset BaseTime = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CostEntry_SameCurrency_ShouldAutoPopulateBaseAmount_AndRejectMismatch()
    {
        Result<CostEntry> autoBase = CostEntry.Create(1540.50m, null, null, Czk);
        autoBase.IsSuccess.ShouldBeTrue();
        autoBase.Value.OriginalCurrency.ShouldBe(Czk);
        autoBase.Value.BaseAmount.ShouldBe(1540.50m);

        Result<CostEntry> mismatch = CostEntry.Create(1540.50m, "CZK", 1600m, Czk);
        mismatch.IsFailure.ShouldBeTrue();
        mismatch.Error.ShouldBe(CostErrors.MismatchedSameCurrencyAmount);
    }

    [Fact]
    public void CostEntry_ForeignCurrency_ShouldRequireBaseAmountUnlessZero()
    {
        Result<CostEntry> missingBase = CostEntry.Create(65.40m, "EUR", null, Czk);
        missingBase.IsFailure.ShouldBeTrue();
        missingBase.Error.ShouldBe(CostErrors.ForeignCurrencyRequiresBaseAmount);

        Result<CostEntry> validForeign = CostEntry.Create(65.40m, "eur", 1648.08m, Czk);
        validForeign.IsSuccess.ShouldBeTrue();
        validForeign.Value.OriginalCurrency.Value.ShouldBe("EUR");
        validForeign.Value.BaseAmount.ShouldBe(1648.08m);

        Result<CostEntry> freeCharging = CostEntry.Create(0m, "EUR", null, Czk);
        freeCharging.IsSuccess.ShouldBeTrue();
        freeCharging.Value.BaseAmount.ShouldBe(0m);
    }

    [Fact]
    public void OdometerTimelineValidator_ShouldEnforceInitialAndNeighboringBounds()
    {
        Vehicle vehicle = CreatePhevVehicle(initialKm: 10_000);
        var bounds = new OdometerTimelineBounds(
            LowerBound: Odometer.Create(12_000).Value,
            UpperBound: Odometer.Create(13_000).Value);

        OdometerTimelineValidator.Validate(vehicle, Odometer.Create(9_900).Value, default)
            .Error.Code.ShouldBe("Odometer.BelowInitialOdometer");

        OdometerTimelineValidator.Validate(vehicle, Odometer.Create(11_950).Value, bounds)
            .Error.Code.ShouldBe("Odometer.BelowPrecedingRecord");

        OdometerTimelineValidator.Validate(vehicle, Odometer.Create(13_050).Value, bounds)
            .Error.Code.ShouldBe("Odometer.AboveSubsequentRecord");

        OdometerTimelineValidator.Validate(vehicle, Odometer.Create(12_450).Value, bounds)
            .IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void FuelConsumptionCalculator_ShouldAccumulatePartials_BreakOnMissed_AndIsolateDualFuels()
    {
        Vehicle phev = CreatePhevVehicle(initialKm: 10_000);
        CostEntry dummyCost = CostEntry.Create(1000m, "CZK", null, Czk).Value;

        // Petrol chain:
        // 1) Baseline full tank @ 10,000 km -> null
        FuelingRecord p1 = CreateRecord(phev, BaseTime, 10_000, FuelType.Petrol, 45m, dummyCost, isFull: true, missed: false);
        // 2) Partial top-up @ 10,300 km (20 L) -> null
        FuelingRecord p2 = CreateRecord(phev, BaseTime.AddDays(3), 10_300, FuelType.Petrol, 20m, dummyCost, isFull: false, missed: false);
        // 3) Full tank @ 10,800 km (30 L) -> (20 + 30) / 800 * 100 = 6.25 L/100km
        FuelingRecord p3 = CreateRecord(phev, BaseTime.AddDays(7), 10_800, FuelType.Petrol, 30m, dummyCost, isFull: true, missed: false);
        // 4) Missed previous receipt @ 11,600 km (42 L, full) -> null, becomes new baseline
        FuelingRecord p4 = CreateRecord(phev, BaseTime.AddDays(15), 11_600, FuelType.Petrol, 42m, dummyCost, isFull: true, missed: true);
        // 5) Full tank @ 12,100 km (35 L) -> 35 / 500 * 100 = 7.00 L/100km
        FuelingRecord p5 = CreateRecord(phev, BaseTime.AddDays(20), 12_100, FuelType.Petrol, 35m, dummyCost, isFull: true, missed: false);

        // Interleaved Electric chain:
        // E1) Baseline 100% charge @ 10,100 km -> null
        FuelingRecord e1 = CreateRecord(phev, BaseTime.AddDays(1), 10_100, FuelType.Electric, 18m, dummyCost, isFull: true, missed: false);
        // E2) Full 100% charge @ 10,200 km (16.5 kWh) -> 16.5 / 100 * 100 = 16.50 kWh/100km
        FuelingRecord e2 = CreateRecord(phev, BaseTime.AddDays(2), 10_200, FuelType.Electric, 16.5m, dummyCost, isFull: true, missed: false);

        FuelConsumptionCalculator.RecalculateAll([p5, e2, p2, p1, p4, e1, p3]);

        p1.ConsumptionPer100Km.ShouldBeNull();
        p2.ConsumptionPer100Km.ShouldBeNull();
        p3.ConsumptionPer100Km.ShouldBe(6.25m);
        p4.ConsumptionPer100Km.ShouldBeNull();
        p5.ConsumptionPer100Km.ShouldBe(7.00m);

        e1.ConsumptionPer100Km.ShouldBeNull();
        e2.ConsumptionPer100Km.ShouldBe(16.50m);
        e2.Unit.ShouldBe(FuelUnit.KilowattHours);
    }

    [Fact]
    public void FuelingRecord_Create_WithUnsupportedFuelType_ShouldFail()
    {
        Vehicle phev = CreatePhevVehicle(initialKm: 5_000);
        CostEntry cost = CostEntry.Create(1500m, "CZK", null, Czk).Value;

        Result<FuelingRecord> result = FuelingRecord.Create(
            phev,
            BaseTime,
            Odometer.Create(5_200).Value,
            FuelType.Diesel,
            40m,
            cost,
            isFullTank: true,
            missedPreviousFueling: false,
            stationName: "Benzina",
            notes: null,
            nowUtc: BaseTime.AddHours(1));

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Fueling.UnsupportedFuelType");
    }

    private static Vehicle CreatePhevVehicle(int initialKm) =>
        Vehicle.Create(
            Guid.CreateVersion7(),
            "Superb iV",
            "Škoda",
            "Superb iV",
            2024,
            null,
            null,
            FuelType.Petrol,
            FuelType.Electric,
            Czk,
            Odometer.Create(initialKm).Value,
            null,
            BaseTime).Value;

    private static FuelingRecord CreateRecord(
        Vehicle vehicle,
        DateTimeOffset timestamp,
        int km,
        FuelType fuel,
        decimal qty,
        CostEntry cost,
        bool isFull,
        bool missed) =>
        FuelingRecord.Create(
            vehicle,
            timestamp,
            Odometer.Create(km).Value,
            fuel,
            qty,
            cost,
            isFull,
            missed,
            stationName: null,
            notes: null,
            nowUtc: BaseTime.AddDays(30)).Value;
}
