using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Domain.Fuelings;

/// <summary>
/// Domain event raised when a fueling record is permanently deleted so dependent infrastructure
/// (such as physical receipt attachments) can clean up associated files after commit.
/// </summary>
/// <param name="FuelingRecordId">The identifier of the deleted fueling record.</param>
/// <param name="VehicleId">The identifier of the owning vehicle.</param>
/// <param name="OccurredOnUtc">The UTC timestamp when deletion occurred.</param>
public sealed record FuelingRecordDeletedDomainEvent(
    Guid FuelingRecordId,
    Guid VehicleId,
    DateTimeOffset OccurredOnUtc) : DomainEventBase(OccurredOnUtc);

/// <summary>
/// Catalog of structured domain errors for fueling and charging records.
/// </summary>
public static class FuelingErrors
{
    /// <summary>Maximum allowed station name length.</summary>
    public const int MaxStationNameLength = 120;

    /// <summary>Maximum allowed notes length.</summary>
    public const int MaxNotesLength = 1000;

    /// <summary>Maximum plausible quantity in liters, kg, or kWh for a single fueling/charging session.</summary>
    public const decimal MaxQuantity = 10_000m;

    /// <summary>Returned when the fueled quantity is zero, negative, or exceeds <see cref="MaxQuantity"/>.</summary>
    public static readonly Error InvalidQuantity = Error.Validation(
        "Fueling.InvalidQuantity",
        $"Quantity must be greater than 0 and at most {MaxQuantity:N0}.");

    /// <summary>Returned when the fueling timestamp is unreasonably far in the future.</summary>
    public static readonly Error FutureTimestamp = Error.Validation(
        "Fueling.FutureTimestamp",
        "Fueling timestamp cannot be in the future.");

    /// <summary>Returned when station name exceeds <see cref="MaxStationNameLength"/>.</summary>
    public static readonly Error StationNameTooLong = Error.Validation(
        "Fueling.StationNameTooLong",
        $"Station name cannot exceed {MaxStationNameLength} characters.");

    /// <summary>Returned when notes exceed <see cref="MaxNotesLength"/>.</summary>
    public static readonly Error NotesTooLong = Error.Validation(
        "Fueling.NotesTooLong",
        $"Notes cannot exceed {MaxNotesLength} characters.");

    /// <summary>Creates a business-rule error when attempting to log a fuel type unsupported by the vehicle.</summary>
    /// <param name="attempted">The attempted fuel type.</param>
    /// <param name="primary">The vehicle's primary fuel type.</param>
    /// <param name="secondary">The vehicle's optional secondary fuel type.</param>
    /// <returns>A structured <see cref="Error"/>.</returns>
    public static Error UnsupportedFuelType(FuelType attempted, FuelType primary, FuelType? secondary) =>
        Error.Problem(
            "Fueling.UnsupportedFuelType",
            secondary.HasValue
                ? $"Fuel type '{attempted}' is not supported by this vehicle (supported: {primary}, {secondary.Value})."
                : $"Fuel type '{attempted}' is not supported by this vehicle (supported: {primary}).");

    /// <summary>Creates a not-found error for a fueling record identifier.</summary>
    /// <param name="fuelingId">The fueling record identifier.</param>
    /// <returns>A structured not-found <see cref="Error"/>.</returns>
    public static Error NotFound(Guid fuelingId) => Error.NotFound(
        "Fueling.NotFound",
        $"Fueling record with ID '{fuelingId}' was not found.");
}
