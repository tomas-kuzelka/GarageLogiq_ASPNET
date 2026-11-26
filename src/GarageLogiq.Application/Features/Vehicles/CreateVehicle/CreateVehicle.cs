using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Features.Vehicles.CreateVehicle;

/// <summary>
/// Command to register a new vehicle in the authenticated user's garage.
/// </summary>
/// <param name="Name">The display name / nickname of the vehicle.</param>
/// <param name="Make">The vehicle manufacturer.</param>
/// <param name="Model">The vehicle model.</param>
/// <param name="ManufactureYear">The manufacture year.</param>
/// <param name="PrimaryFuelType">The primary fuel or energy type (case-insensitive enum name).</param>
/// <param name="SecondaryFuelType">Optional secondary fuel or energy type for bi-fuel/PHEV vehicles.</param>
/// <param name="BaseCurrency">The 3-letter ISO currency code (e.g. <c>CZK</c>).</param>
/// <param name="InitialOdometerKm">The starting odometer reading in kilometers.</param>
/// <param name="LicensePlate">Optional license plate.</param>
/// <param name="Vin">Optional 17-character ISO 3779 VIN.</param>
/// <param name="Notes">Optional free-form notes.</param>
public sealed record CreateVehicleCommand(
    string Name,
    string Make,
    string Model,
    int ManufactureYear,
    string PrimaryFuelType,
    string? SecondaryFuelType,
    string BaseCurrency,
    int InitialOdometerKm,
    string? LicensePlate = null,
    string? Vin = null,
    string? Notes = null) : ICommand<VehicleDetailResponse>;

internal sealed class CreateVehicleValidator : AbstractValidator<CreateVehicleCommand>
{
    public CreateVehicleValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(VehicleErrors.MaxNameLength);
        RuleFor(x => x.Make).NotEmpty().MaximumLength(VehicleErrors.MaxMakeLength);
        RuleFor(x => x.Model).NotEmpty().MaximumLength(VehicleErrors.MaxModelLength);
        RuleFor(x => x.ManufactureYear).InclusiveBetween(VehicleErrors.MinManufactureYear, 2100);
        RuleFor(x => x.PrimaryFuelType)
            .NotEmpty()
            .Must(BeValidFuelType)
            .WithMessage("PrimaryFuelType must be a valid FuelType value.");
        RuleFor(x => x.SecondaryFuelType)
            .Must(v => string.IsNullOrWhiteSpace(v) || BeValidFuelType(v))
            .WithMessage("SecondaryFuelType must be a valid FuelType value when provided.");
        RuleFor(x => x.BaseCurrency).NotEmpty().Length(3);
        RuleFor(x => x.InitialOdometerKm).InclusiveBetween(0, VehicleErrors.MaxOdometerKm);
        RuleFor(x => x.Notes).MaximumLength(VehicleErrors.MaxNotesLength);
    }

    private static bool BeValidFuelType(string? raw) =>
        Enum.TryParse<FuelType>(raw, ignoreCase: true, out FuelType parsed) && Enum.IsDefined(parsed);
}

internal sealed class CreateVehicleCommandHandler(
    ICurrentUser currentUser,
    IVehicleRepository vehicleRepository,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateVehicleCommand, VehicleDetailResponse>
{
    public async Task<Result<VehicleDetailResponse>> HandleAsync(
        CreateVehicleCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<CurrencyCode> currencyResult = CurrencyCode.Create(command.BaseCurrency);
        Result<Odometer> odometerResult = Odometer.Create(command.InitialOdometerKm);
        Result<LicensePlate?> plateResult = LicensePlate.CreateOptional(command.LicensePlate);
        Result<Vin?> vinResult = Vin.CreateOptional(command.Vin);

        Result[] valueChecks = [currencyResult, odometerResult, plateResult, vinResult];
        if (valueChecks.Any(r => r.IsFailure))
        {
            return Result.Failure<VehicleDetailResponse>(ValidationError.FromResults(valueChecks));
        }

        FuelType primaryFuel = Enum.Parse<FuelType>(command.PrimaryFuelType, ignoreCase: true);
        FuelType? secondaryFuel = string.IsNullOrWhiteSpace(command.SecondaryFuelType)
            ? null
            : Enum.Parse<FuelType>(command.SecondaryFuelType, ignoreCase: true);

        if (vinResult.Value is not null &&
            await vehicleRepository.ExistsWithVinForOwnerAsync(currentUser.UserId, vinResult.Value, null, cancellationToken))
        {
            return Result.Failure<VehicleDetailResponse>(VehicleErrors.DuplicateVin);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        Result<Vehicle> vehicleResult = Vehicle.Create(
            currentUser.UserId,
            command.Name,
            command.Make,
            command.Model,
            command.ManufactureYear,
            plateResult.Value,
            vinResult.Value,
            primaryFuel,
            secondaryFuel,
            currencyResult.Value,
            odometerResult.Value,
            command.Notes,
            nowUtc);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<VehicleDetailResponse>(vehicleResult.Error);
        }

        vehicleRepository.Add(vehicleResult.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(VehicleDetailResponse.FromDomain(vehicleResult.Value));
    }
}
