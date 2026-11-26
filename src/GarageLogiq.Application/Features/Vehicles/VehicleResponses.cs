using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Features.Vehicles;

/// <summary>
/// Lightweight summary read-model representing a vehicle in garage list views.
/// </summary>
/// <param name="Id">The unique vehicle identifier.</param>
/// <param name="Name">The display name / nickname of the vehicle.</param>
/// <param name="Make">The vehicle manufacturer.</param>
/// <param name="Model">The vehicle model.</param>
/// <param name="ManufactureYear">The year of manufacture.</param>
/// <param name="LicensePlate">Optional normalized license plate.</param>
/// <param name="PrimaryFuelType">The primary fuel/energy type.</param>
/// <param name="SecondaryFuelType">Optional secondary fuel/energy type.</param>
/// <param name="BaseCurrency">The 3-letter ISO currency code used for cost statistics.</param>
/// <param name="CurrentOdometerKm">The current odometer reading in kilometers.</param>
/// <param name="IsArchived">Indicates whether the vehicle is archived.</param>
public sealed record VehicleSummaryResponse(
    Guid Id,
    string Name,
    string Make,
    string Model,
    int ManufactureYear,
    string? LicensePlate,
    string PrimaryFuelType,
    string? SecondaryFuelType,
    string BaseCurrency,
    int CurrentOdometerKm,
    bool IsArchived);

/// <summary>
/// Detailed read-model representation of a single vehicle.
/// </summary>
/// <param name="Id">The unique vehicle identifier.</param>
/// <param name="OwnerId">The identifier of the owning user.</param>
/// <param name="Name">The display name / nickname of the vehicle.</param>
/// <param name="Make">The vehicle manufacturer.</param>
/// <param name="Model">The vehicle model.</param>
/// <param name="ManufactureYear">The year of manufacture.</param>
/// <param name="LicensePlate">Optional normalized license plate.</param>
/// <param name="Vin">Optional 17-character ISO 3779 VIN.</param>
/// <param name="PrimaryFuelType">The primary fuel/energy type.</param>
/// <param name="SecondaryFuelType">Optional secondary fuel/energy type.</param>
/// <param name="BaseCurrency">The 3-letter ISO currency code used for cost statistics.</param>
/// <param name="InitialOdometerKm">The starting odometer reading in kilometers.</param>
/// <param name="CurrentOdometerKm">The highest recorded odometer reading in kilometers.</param>
/// <param name="IsArchived">Indicates whether the vehicle is archived.</param>
/// <param name="Notes">Optional notes about the vehicle.</param>
/// <param name="CreatedAtUtc">The UTC creation timestamp.</param>
/// <param name="UpdatedAtUtc">The UTC last-modification timestamp, if modified.</param>
public sealed record VehicleDetailResponse(
    Guid Id,
    Guid OwnerId,
    string Name,
    string Make,
    string Model,
    int ManufactureYear,
    string? LicensePlate,
    string? Vin,
    string PrimaryFuelType,
    string? SecondaryFuelType,
    string BaseCurrency,
    int InitialOdometerKm,
    int CurrentOdometerKm,
    bool IsArchived,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc)
{
    /// <summary>Maps a domain <see cref="Vehicle"/> aggregate to a <see cref="VehicleDetailResponse"/>.</summary>
    /// <param name="vehicle">The vehicle aggregate.</param>
    /// <returns>A mapped <see cref="VehicleDetailResponse"/>.</returns>
    public static VehicleDetailResponse FromDomain(Vehicle vehicle)
    {
        ArgumentNullException.ThrowIfNull(vehicle);

        return new VehicleDetailResponse(
            vehicle.Id,
            vehicle.OwnerId,
            vehicle.Name,
            vehicle.Make,
            vehicle.Model,
            vehicle.ManufactureYear,
            vehicle.LicensePlate?.Value,
            vehicle.Vin?.Value,
            vehicle.PrimaryFuelType.ToString(),
            vehicle.SecondaryFuelType?.ToString(),
            vehicle.BaseCurrency.Value,
            vehicle.InitialOdometer.Kilometers,
            vehicle.CurrentOdometer.Kilometers,
            vehicle.IsArchived,
            vehicle.Notes,
            vehicle.CreatedAtUtc,
            vehicle.UpdatedAtUtc);
    }
}
