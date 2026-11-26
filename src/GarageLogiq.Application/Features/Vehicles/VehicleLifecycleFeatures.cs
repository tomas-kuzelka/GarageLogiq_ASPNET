using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Authorization;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Features.Vehicles;

/// <summary>
/// Query to retrieve a paginated list of vehicles belonging to the authenticated user.
/// </summary>
/// <param name="Page">The 1-based page number.</param>
/// <param name="PageSize">The number of items per page (<c>1..100</c>).</param>
/// <param name="IncludeArchived">Whether archived vehicles should be included in the result.</param>
/// <param name="Search">Optional substring filter on name, make, model, or license plate.</param>
public sealed record GetVehiclesQuery(
    int Page = 1,
    int PageSize = 20,
    bool IncludeArchived = false,
    string? Search = null) : IQuery<PagedList<VehicleSummaryResponse>>;

internal sealed class GetVehiclesValidator : AbstractValidator<GetVehiclesQuery>
{
    public GetVehiclesValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

internal sealed class GetVehiclesQueryHandler(
    ICurrentUser currentUser,
    IVehicleRepository vehicleRepository) : IQueryHandler<GetVehiclesQuery, PagedList<VehicleSummaryResponse>>
{
    public async Task<Result<PagedList<VehicleSummaryResponse>>> HandleAsync(
        GetVehiclesQuery query,
        CancellationToken cancellationToken = default)
    {
        PagedList<VehicleSummaryResponse> page = await vehicleRepository.GetPageForUserAsync(
            currentUser.UserId,
            query.IncludeArchived,
            query.Search,
            query.Page,
            query.PageSize,
            cancellationToken);

        return Result.Success(page);
    }
}

/// <summary>
/// Query to retrieve detailed information about a single vehicle accessible to the current user.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
public sealed record GetVehicleByIdQuery(Guid VehicleId) : IQuery<VehicleDetailResponse>;

internal sealed class GetVehicleByIdQueryHandler(
    ICurrentUser currentUser,
    IVehicleRepository vehicleRepository) : IQueryHandler<GetVehicleByIdQuery, VehicleDetailResponse>
{
    public async Task<Result<VehicleDetailResponse>> HandleAsync(
        GetVehicleByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        VehicleDetailResponse? detail = await vehicleRepository.GetDetailForUserAsync(
            query.VehicleId,
            currentUser.UserId,
            cancellationToken);

        return detail is null
            ? Result.Failure<VehicleDetailResponse>(VehicleErrors.NotFound(query.VehicleId))
            : Result.Success(detail);
    }
}

/// <summary>
/// Command to update descriptive and powertrain attributes of an active vehicle.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
/// <param name="Name">The updated display name.</param>
/// <param name="Make">The updated manufacturer.</param>
/// <param name="Model">The updated model.</param>
/// <param name="ManufactureYear">The updated manufacture year.</param>
/// <param name="PrimaryFuelType">The updated primary fuel type.</param>
/// <param name="SecondaryFuelType">Optional updated secondary fuel type.</param>
/// <param name="InitialOdometerKm">The updated starting odometer reading in kilometers.</param>
/// <param name="LicensePlate">Optional updated license plate.</param>
/// <param name="Vin">Optional updated 17-character VIN.</param>
/// <param name="Notes">Optional updated notes.</param>
public sealed record UpdateVehicleCommand(
    Guid VehicleId,
    string Name,
    string Make,
    string Model,
    int ManufactureYear,
    string PrimaryFuelType,
    string? SecondaryFuelType,
    int InitialOdometerKm,
    string? LicensePlate = null,
    string? Vin = null,
    string? Notes = null) : ICommand<VehicleDetailResponse>;

internal sealed class UpdateVehicleValidator : AbstractValidator<UpdateVehicleCommand>
{
    public UpdateVehicleValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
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
        RuleFor(x => x.InitialOdometerKm).InclusiveBetween(0, VehicleErrors.MaxOdometerKm);
        RuleFor(x => x.Notes).MaximumLength(VehicleErrors.MaxNotesLength);
    }

    private static bool BeValidFuelType(string? raw) =>
        Enum.TryParse<FuelType>(raw, ignoreCase: true, out FuelType parsed) && Enum.IsDefined(parsed);
}

internal sealed class UpdateVehicleCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IVehicleRepository vehicleRepository,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVehicleCommand, VehicleDetailResponse>
{
    public async Task<Result<VehicleDetailResponse>> HandleAsync(
        UpdateVehicleCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> accessResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (accessResult.IsFailure)
        {
            return Result.Failure<VehicleDetailResponse>(accessResult.Error);
        }

        Vehicle vehicle = accessResult.Value;

        Result<Odometer> odometerResult = Odometer.Create(command.InitialOdometerKm);
        Result<LicensePlate?> plateResult = LicensePlate.CreateOptional(command.LicensePlate);
        Result<Vin?> vinResult = Vin.CreateOptional(command.Vin);

        Result[] checks = [odometerResult, plateResult, vinResult];
        if (checks.Any(r => r.IsFailure))
        {
            return Result.Failure<VehicleDetailResponse>(ValidationError.FromResults(checks));
        }

        if (vinResult.Value is not null &&
            await vehicleRepository.ExistsWithVinForOwnerAsync(
                vehicle.OwnerId,
                vinResult.Value,
                vehicle.Id,
                cancellationToken))
        {
            return Result.Failure<VehicleDetailResponse>(VehicleErrors.DuplicateVin);
        }

        FuelType primaryFuel = Enum.Parse<FuelType>(command.PrimaryFuelType, ignoreCase: true);
        FuelType? secondaryFuel = string.IsNullOrWhiteSpace(command.SecondaryFuelType)
            ? null
            : Enum.Parse<FuelType>(command.SecondaryFuelType, ignoreCase: true);

        Result updateResult = vehicle.UpdateDetails(
            command.Name,
            command.Make,
            command.Model,
            command.ManufactureYear,
            plateResult.Value,
            vinResult.Value,
            primaryFuel,
            secondaryFuel,
            odometerResult.Value,
            command.Notes,
            timeProvider.GetUtcNow().Year);

        if (updateResult.IsFailure)
        {
            return Result.Failure<VehicleDetailResponse>(updateResult.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(VehicleDetailResponse.FromDomain(vehicle));
    }
}

/// <summary>
/// Command to advance the current odometer reading of an active vehicle.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
/// <param name="OdometerKm">The new odometer reading in kilometers.</param>
public sealed record UpdateVehicleOdometerCommand(Guid VehicleId, int OdometerKm) : ICommand;

internal sealed class UpdateVehicleOdometerValidator : AbstractValidator<UpdateVehicleOdometerCommand>
{
    public UpdateVehicleOdometerValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.OdometerKm).InclusiveBetween(0, VehicleErrors.MaxOdometerKm);
    }
}

internal sealed class UpdateVehicleOdometerCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateVehicleOdometerCommand>
{
    public async Task<Result> HandleAsync(
        UpdateVehicleOdometerCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> accessResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (accessResult.IsFailure)
        {
            return Result.Failure(accessResult.Error);
        }

        Result<Odometer> odometerResult = Odometer.Create(command.OdometerKm);
        if (odometerResult.IsFailure)
        {
            return Result.Failure(odometerResult.Error);
        }

        Result updateResult = accessResult.Value.UpdateOdometer(odometerResult.Value);
        if (updateResult.IsFailure)
        {
            return updateResult;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>
/// Command to archive or restore a vehicle.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
/// <param name="IsArchived">When <see langword="true"/>, archives the vehicle; otherwise restores it.</param>
public sealed record SetVehicleArchiveStatusCommand(Guid VehicleId, bool IsArchived) : ICommand;

internal sealed class SetVehicleArchiveStatusValidator : AbstractValidator<SetVehicleArchiveStatusCommand>
{
    public SetVehicleArchiveStatusValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
    }
}

internal sealed class SetVehicleArchiveStatusCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IUnitOfWork unitOfWork) : ICommandHandler<SetVehicleArchiveStatusCommand>
{
    public async Task<Result> HandleAsync(
        SetVehicleArchiveStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> accessResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Manage,
            cancellationToken);

        if (accessResult.IsFailure)
        {
            return Result.Failure(accessResult.Error);
        }

        accessResult.Value.SetArchived(command.IsArchived);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// Command to permanently delete a vehicle and trigger physical cleanup of associated attachments.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
public sealed record DeleteVehicleCommand(Guid VehicleId) : ICommand;

internal sealed class DeleteVehicleValidator : AbstractValidator<DeleteVehicleCommand>
{
    public DeleteVehicleValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
    }
}

internal sealed class DeleteVehicleCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IVehicleRepository vehicleRepository,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteVehicleCommand>
{
    public async Task<Result> HandleAsync(
        DeleteVehicleCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> accessResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Manage,
            cancellationToken);

        if (accessResult.IsFailure)
        {
            return Result.Failure(accessResult.Error);
        }

        Vehicle vehicle = accessResult.Value;
        vehicle.MarkDeleted(timeProvider.GetUtcNow());
        vehicleRepository.Remove(vehicle);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
