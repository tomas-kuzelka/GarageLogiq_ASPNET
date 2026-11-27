using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Vehicles;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Maintenance;

public sealed class MaintenanceDomainTests
{
    private static readonly CurrencyCode Czk = CurrencyCode.Create("CZK").Value;
    private static readonly DateOnly Today = new(2026, 11, 26);

    [Fact]
    public void Create_WithItemizedEntries_ShouldComputeTotalFromItemsAndPreserveSortOrder()
    {
        Vehicle vehicle = CreateVehicle();
        MaintenanceItemDraft[] items =
        [
            new("Olej Mobil1 ESP 5W-30 (5L)", 1490.00m, "MOB-5W30-5L"),
            new("Olejový filtr MANN", 320.50m, "W 712/95"),
            new("Práce servisu", 1200.00m)
        ];

        Result<MaintenanceRecord> result = MaintenanceRecord.Create(
            vehicle,
            Today.AddDays(-5),
            Odometer.Create(45_000).Value,
            MaintenanceCategory.OilChange,
            "Pravidelná výměna oleje",
            originalAmount: null,
            originalCurrencyCode: null,
            baseAmount: null,
            workshopName: "Auto Servis Novák",
            notes: "Včetně vynulování intervalu",
            itemDrafts: items,
            completedReminderId: null,
            todayUtc: Today);

        result.IsSuccess.ShouldBeTrue();
        MaintenanceRecord record = result.Value;
        record.Cost.OriginalAmount.ShouldBe(3010.50m);
        record.Cost.BaseAmount.ShouldBe(3010.50m);
        record.Cost.OriginalCurrency.ShouldBe(Czk);
        record.Items.Count.ShouldBe(3);
        record.Items[0].SortOrder.ShouldBe(0);
        record.Items[1].PartNumber.ShouldBe("W 712/95");
        record.Items[2].SortOrder.ShouldBe(2);
    }

    [Fact]
    public void Create_WhenExplicitTotalContradictsItemsSum_ShouldFailWithTotalDoesNotMatchItemsSum()
    {
        Vehicle vehicle = CreateVehicle();
        MaintenanceItemDraft[] items =
        [
            new("Brzdové destičky ATE", 1800m),
            new("Práce", 1000m)
        ];

        Result<MaintenanceRecord> result = MaintenanceRecord.Create(
            vehicle,
            Today,
            Odometer.Create(50_000).Value,
            MaintenanceCategory.Brakes,
            "Přední brzdy",
            originalAmount: 2500m, // Contradicts 2800m!
            originalCurrencyCode: "CZK",
            baseAmount: null,
            workshopName: null,
            notes: null,
            itemDrafts: items,
            completedReminderId: null,
            todayUtc: Today);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MaintenanceErrors.TotalDoesNotMatchItemsSum);
    }

    [Fact]
    public void Create_WithLumpSumForeignCurrency_ShouldValidateConversionAndSucceed()
    {
        Vehicle vehicle = CreateVehicle();

        Result<MaintenanceRecord> result = MaintenanceRecord.Create(
            vehicle,
            Today.AddDays(-10),
            Odometer.Create(48_200).Value,
            MaintenanceCategory.DiagnosticsAndRepair,
            "Oprava defektu na dovolené",
            originalAmount: 45.00m,
            originalCurrencyCode: "EUR",
            baseAmount: 1138.50m,
            workshopName: "Reifenservice Salzburg",
            notes: null,
            itemDrafts: null,
            completedReminderId: null,
            todayUtc: Today);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Cost.OriginalCurrency.Value.ShouldBe("EUR");
        result.Value.Cost.OriginalAmount.ShouldBe(45.00m);
        result.Value.Cost.BaseAmount.ShouldBe(1138.50m);
        result.Value.Items.ShouldBeEmpty();
    }

    [Fact]
    public void Create_WithoutItemsAndWithoutOriginalAmount_ShouldFailWithMissingTotalAmount()
    {
        Vehicle vehicle = CreateVehicle();

        Result<MaintenanceRecord> result = MaintenanceRecord.Create(
            vehicle,
            Today,
            Odometer.Create(40_000).Value,
            MaintenanceCategory.InspectionStk,
            "STK a emise",
            originalAmount: null,
            originalCurrencyCode: null,
            baseAmount: null,
            workshopName: null,
            notes: null,
            itemDrafts: null,
            completedReminderId: null,
            todayUtc: Today);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MaintenanceErrors.MissingTotalAmount);
    }

    private static Vehicle CreateVehicle() =>
        Vehicle.Create(
            Guid.CreateVersion7(),
            "Octavia IV",
            "Škoda",
            "Octavia",
            2022,
            null,
            null,
            FuelType.Diesel,
            null,
            Czk,
            Odometer.Create(30_000).Value,
            null,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)).Value;
}
