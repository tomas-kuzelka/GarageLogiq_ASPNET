using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Vehicles;

/// <summary>
/// Catalog of structured domain errors for the <see cref="Vehicle"/> aggregate and its value objects.
/// </summary>
public static class VehicleErrors
{
    /// <summary>Maximum allowed length for a vehicle display name.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Maximum allowed length for a vehicle make/manufacturer.</summary>
    public const int MaxMakeLength = 60;

    /// <summary>Maximum allowed length for a vehicle model.</summary>
    public const int MaxModelLength = 80;

    /// <summary>Maximum allowed length for vehicle notes.</summary>
    public const int MaxNotesLength = 1000;

    /// <summary>Minimum plausible manufacture year for motor vehicles.</summary>
    public const int MinManufactureYear = 1886;

    /// <summary>Maximum allowed odometer reading in kilometers.</summary>
    public const int MaxOdometerKm = 9_999_999;

    /// <summary>Returned when a vehicle display name is empty or exceeds <see cref="MaxNameLength"/>.</summary>
    public static readonly Error InvalidName = Error.Validation(
        "Vehicle.InvalidName",
        $"Vehicle name is required and cannot exceed {MaxNameLength} characters.");

    /// <summary>Returned when a vehicle make is empty or exceeds <see cref="MaxMakeLength"/>.</summary>
    public static readonly Error InvalidMake = Error.Validation(
        "Vehicle.InvalidMake",
        $"Vehicle make is required and cannot exceed {MaxMakeLength} characters.");

    /// <summary>Returned when a vehicle model is empty or exceeds <see cref="MaxModelLength"/>.</summary>
    public static readonly Error InvalidModel = Error.Validation(
        "Vehicle.InvalidModel",
        $"Vehicle model is required and cannot exceed {MaxModelLength} characters.");

    /// <summary>Returned when a vehicle manufacture year is outside the plausible historical/current range.</summary>
    public static readonly Error InvalidManufactureYear = Error.Validation(
        "Vehicle.InvalidManufactureYear",
        "Vehicle manufacture year must be between 1886 and next calendar year.");

    /// <summary>Returned when vehicle notes exceed <see cref="MaxNotesLength"/>.</summary>
    public static readonly Error NotesTooLong = Error.Validation(
        "Vehicle.NotesTooLong",
        $"Vehicle notes cannot exceed {MaxNotesLength} characters.");

    /// <summary>Returned when an odometer reading is negative or exceeds <see cref="MaxOdometerKm"/>.</summary>
    public static readonly Error InvalidOdometer = Error.Validation(
        "Vehicle.InvalidOdometer",
        $"Odometer reading must be between 0 and {MaxOdometerKm} km.");

    /// <summary>Returned when attempting a standalone odometer update lower than the current maximum reading.</summary>
    public static readonly Error OdometerCannotDecrease = Error.Problem(
        "Vehicle.OdometerCannotDecrease",
        "Standalone odometer update cannot be lower than the vehicle's current odometer reading.");

    /// <summary>Returned when attempting to set initial odometer above the current odometer.</summary>
    public static readonly Error InitialOdometerExceedsCurrent = Error.Problem(
        "Vehicle.InitialOdometerExceedsCurrent",
        "Initial odometer reading cannot exceed the vehicle's current odometer reading.");

    /// <summary>Returned when a VIN does not conform to the 17-character ISO 3779 format.</summary>
    public static readonly Error InvalidVin = Error.Validation(
        "Vehicle.InvalidVin",
        "VIN must be exactly 17 alphanumeric characters and cannot contain letters I, O, or Q (ISO 3779).");

    /// <summary>Returned when a license plate has invalid length or unsupported characters.</summary>
    public static readonly Error InvalidLicensePlate = Error.Validation(
        "Vehicle.InvalidLicensePlate",
        "License plate must be 2 to 15 characters containing only letters, digits, spaces, or hyphens.");

    /// <summary>Returned when primary and secondary fuel types are identical.</summary>
    public static readonly Error DuplicateSecondaryFuelType = Error.Validation(
        "Vehicle.DuplicateSecondaryFuelType",
        "Secondary fuel type must differ from the primary fuel type.");

    /// <summary>Returned when another vehicle owned by the same user already uses the specified VIN.</summary>
    public static readonly Error DuplicateVin = Error.Conflict(
        "Vehicle.DuplicateVin",
        "You already have a vehicle registered with this VIN.");

    /// <summary>Returned when attempting operational updates on an archived vehicle.</summary>
    public static readonly Error Archived = Error.Problem(
        "Vehicle.Archived",
        "Archived vehicles cannot be modified until restored.");

    /// <summary>Creates a not-found error (also used when a vehicle belongs to another user to prevent IDOR).</summary>
    /// <param name="vehicleId">The requested vehicle identifier.</param>
    /// <returns>A structured not-found <see cref="Error"/>.</returns>
    public static Error NotFound(Guid vehicleId) => Error.NotFound(
        "Vehicle.NotFound",
        $"Vehicle with ID '{vehicleId}' was not found.");
}
