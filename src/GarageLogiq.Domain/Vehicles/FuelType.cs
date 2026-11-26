namespace GarageLogiq.Domain.Vehicles;

/// <summary>
/// Supported fuel and energy types for primary and secondary vehicle powertrains.
/// </summary>
public enum FuelType
{
    /// <summary>Gasoline / Petrol (measured in liters).</summary>
    Petrol = 1,

    /// <summary>Diesel fuel (measured in liters).</summary>
    Diesel = 2,

    /// <summary>Liquefied petroleum gas (measured in liters).</summary>
    Lpg = 3,

    /// <summary>Compressed natural gas (measured in kilograms).</summary>
    Cng = 4,

    /// <summary>Battery electric energy (measured in kilowatt-hours).</summary>
    Electric = 5,

    /// <summary>Hydrogen fuel cell (measured in kilograms).</summary>
    Hydrogen = 6,

    /// <summary>Bioethanol E85 blend (measured in liters).</summary>
    EthanolE85 = 7
}

/// <summary>
/// Physical measurement units used when recording fueling or charging quantities.
/// </summary>
public enum FuelUnit
{
    /// <summary>Volume in liters (<c>l</c>).</summary>
    Liters = 1,

    /// <summary>Mass in kilograms (<c>kg</c>).</summary>
    Kilograms = 2,

    /// <summary>Electrical energy in kilowatt-hours (<c>kWh</c>).</summary>
    KilowattHours = 3
}

/// <summary>
/// Domain helper methods mapping <see cref="FuelType"/> values to their canonical <see cref="FuelUnit"/>.
/// </summary>
public static class FuelTypeExtensions
{
    /// <summary>
    /// Returns the standard measurement unit associated with the specified <paramref name="fuelType"/>.
    /// </summary>
    /// <param name="fuelType">The fuel or energy type.</param>
    /// <returns>The canonical <see cref="FuelUnit"/>.</returns>
    public static FuelUnit GetCanonicalUnit(this FuelType fuelType) =>
        fuelType switch
        {
            FuelType.Electric => FuelUnit.KilowattHours,
            FuelType.Cng or FuelType.Hydrogen => FuelUnit.Kilograms,
            _ => FuelUnit.Liters
        };
}
