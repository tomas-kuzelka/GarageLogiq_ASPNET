using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Vehicles;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Vehicles;

public sealed class VehicleDomainTests
{
    [Theory]
    [InlineData("  tmbjj7ne8k0123456 ", "TMBJJ7NE8K0123456")]
    [InlineData("WVWZZZ3CZWE123456", "WVWZZZ3CZWE123456")]
    public void Vin_Create_WithValidIso3779Input_ShouldNormalizeUppercase(string raw, string expected)
    {
        Result<Vin> result = Vin.Create(raw);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("SHORTVIN123")]
    [InlineData("TMBJJ7NE8I0123456")] // Contains forbidden letter 'I'
    [InlineData("TMBJJ7NE8O0123456")] // Contains forbidden letter 'O'
    [InlineData("TMBJJ7NE8Q0123456")] // Contains forbidden letter 'Q'
    public void Vin_Create_WithInvalidCharactersOrLength_ShouldFail(string invalidVin)
    {
        Result<Vin> result = Vin.Create(invalidVin);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(VehicleErrors.InvalidVin);
    }

    [Theory]
    [InlineData("czk", "CZK")]
    [InlineData(" eur ", "EUR")]
    public void CurrencyCode_Create_WithValidCode_ShouldNormalizeUppercase(string raw, string expected)
    {
        Result<CurrencyCode> result = CurrencyCode.Create(raw);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("CZ")]
    [InlineData("EURO")]
    [InlineData("12A")]
    public void CurrencyCode_Create_WithInvalidCode_ShouldFail(string raw)
    {
        CurrencyCode.Create(raw).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Odometer_ShouldEnforceRangeAndComparisonOperators()
    {
        Odometer.Create(-1).IsFailure.ShouldBeTrue();

        Odometer low = Odometer.Create(15_000).Value;
        Odometer high = Odometer.Create(42_500).Value;

        (low < high).ShouldBeTrue();
        (high > low).ShouldBeTrue();
        (low <= Odometer.Create(15_000).Value).ShouldBeTrue();
    }

    [Fact]
    public void FuelType_GetCanonicalUnit_ShouldReturnMatchingPhysicalUnit()
    {
        FuelType.Petrol.GetCanonicalUnit().ShouldBe(FuelUnit.Liters);
        FuelType.Lpg.GetCanonicalUnit().ShouldBe(FuelUnit.Liters);
        FuelType.Cng.GetCanonicalUnit().ShouldBe(FuelUnit.Kilograms);
        FuelType.Electric.GetCanonicalUnit().ShouldBe(FuelUnit.KilowattHours);
    }

    [Fact]
    public void Vehicle_Create_WithDualFuelPlugInHybrid_ShouldSucceedAndSupportBothFuels()
    {
        Result<Vehicle> result = Vehicle.Create(
            Guid.CreateVersion7(),
            "Rodinný Superb iV",
            "Škoda",
            "Superb iV",
            2023,
            LicensePlate.Create("5A8 4321").Value,
            Vin.Create("TMBJW7NP6P7012345").Value,
            FuelType.Petrol,
            FuelType.Electric,
            CurrencyCode.Create("CZK").Value,
            Odometer.Create(28_400).Value,
            "Plug-in hybrid",
            new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));

        result.IsSuccess.ShouldBeTrue();
        Vehicle vehicle = result.Value;
        vehicle.SupportsFuelType(FuelType.Petrol).ShouldBeTrue();
        vehicle.SupportsFuelType(FuelType.Electric).ShouldBeTrue();
        vehicle.SupportsFuelType(FuelType.Diesel).ShouldBeFalse();
        vehicle.CurrentOdometer.Kilometers.ShouldBe(28_400);
        vehicle.DomainEvents.Single().ShouldBeOfType<VehicleCreatedDomainEvent>();
    }

    [Fact]
    public void Vehicle_Create_WhenSecondaryFuelMatchesPrimary_ShouldFailWithDuplicateSecondaryFuelType()
    {
        Result<Vehicle> result = Vehicle.Create(
            Guid.CreateVersion7(),
            "Octavia",
            "Škoda",
            "Octavia",
            2022,
            null,
            null,
            FuelType.Diesel,
            FuelType.Diesel,
            CurrencyCode.Create("CZK").Value,
            Odometer.Create(0).Value,
            null,
            DateTimeOffset.UtcNow);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(VehicleErrors.DuplicateSecondaryFuelType);
    }

    [Fact]
    public void Vehicle_UpdateOdometer_ShouldRejectDecreaseAndArchivedState()
    {
        Vehicle vehicle = Vehicle.Create(
            Guid.CreateVersion7(),
            "Fabia",
            "Škoda",
            "Fabia",
            2020,
            null,
            null,
            FuelType.Petrol,
            FuelType.Lpg,
            CurrencyCode.Create("CZK").Value,
            Odometer.Create(50_000).Value,
            null,
            DateTimeOffset.UtcNow).Value;

        vehicle.UpdateOdometer(Odometer.Create(49_999).Value).Error.ShouldBe(VehicleErrors.OdometerCannotDecrease);
        vehicle.UpdateOdometer(Odometer.Create(52_100).Value).IsSuccess.ShouldBeTrue();
        vehicle.CurrentOdometer.Kilometers.ShouldBe(52_100);

        vehicle.SetArchived(true);
        vehicle.UpdateOdometer(Odometer.Create(55_000).Value).Error.ShouldBe(VehicleErrors.Archived);
    }

    [Fact]
    public void Vehicle_MarkDeleted_ShouldRaiseVehicleDeletedDomainEvent()
    {
        Vehicle vehicle = Vehicle.Create(
            Guid.CreateVersion7(),
            "MX-5",
            "Mazda",
            "MX-5 ND",
            2021,
            null,
            null,
            FuelType.Petrol,
            null,
            CurrencyCode.Create("CZK").Value,
            Odometer.Create(12_000).Value,
            null,
            DateTimeOffset.UtcNow).Value;

        vehicle.ClearDomainEvents();
        vehicle.MarkDeleted(DateTimeOffset.UtcNow);

        vehicle.DomainEvents.Single().ShouldBeOfType<VehicleDeletedDomainEvent>()
            .VehicleId.ShouldBe(vehicle.Id);
    }
}
