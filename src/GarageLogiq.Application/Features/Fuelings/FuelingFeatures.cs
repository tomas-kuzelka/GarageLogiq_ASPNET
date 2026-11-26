using FluentValidation;
using GarageLogiq.Application.Abstractions.Authorization;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Features.Fuelings;

/// <summary>
/// Read-model representation of a fueling or EV charging record, including multi-currency cost details
/// and computed full-to-full consumption.
/// </summary>
/// <param name="Id">The unique fueling record identifier.</param>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="FueledAtUtc">The UTC timestamp when fueling occurred.</param>
/// <param name="OdometerKm">The odometer reading in kilometers.</param>
/// <param name="FuelType">The fuel or energy type dispensed.</param>
/// <param name="Unit">The canonical unit (<c>Liters</c>, <c>Kilograms</c>, or <c>KilowattHours</c>).</param>
/// <param name="Quantity">The dispensed quantity.</param>
/// <param name="UnitPrice">The price per unit in <paramref name="OriginalCurrency"/>.</param>
/// <param name="OriginalAmount">The total transaction amount in <paramref name="OriginalCurrency"/>.</param>
/// <param name="OriginalCurrency">The 3-letter ISO currency code of the payment.</param>
/// <param name="BaseAmount">The settled amount in the vehicle's base accounting currency.</param>
/// <param name="IsFullTank">Indicates whether the tank/battery was filled completely.</param>
/// <param name="MissedPreviousFueling">Indicates whether a prior fueling was omitted before this entry.</param>
/// <param name="ConsumptionPer100Km">Computed consumption per 100 km for closed full-to-full segments, if applicable.</param>
/// <param name="StationName">Optional station name.</param>
/// <param name="Notes">Optional notes.</param>
/// <param name="CreatedAtUtc">The UTC creation timestamp.</param>
/// <param name="UpdatedAtUtc">The UTC last-modification timestamp, if modified.</param>
public sealed record FuelingResponse(
    Guid Id,
    Guid VehicleId,
    DateTimeOffset FueledAtUtc,
    int OdometerKm,
    string FuelType,
    string Unit,
    decimal Quantity,
    decimal UnitPrice,
    decimal OriginalAmount,
    string OriginalCurrency,
    decimal BaseAmount,
    bool IsFullTank,
    bool MissedPreviousFueling,
    decimal? ConsumptionPer100Km,
    string? StationName,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc)
{
    /// <summary>Maps a domain <see cref="FuelingRecord"/> entity to a <see cref="FuelingResponse"/>.</summary>
    /// <param name="record">The domain fueling record.</param>
    /// <returns>A mapped <see cref="FuelingResponse"/>.</returns>
    public static FuelingResponse FromDomain(FuelingRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return new FuelingResponse(
            record.Id,
            record.VehicleId,
            record.FueledAtUtc,
            record.Odometer.Kilometers,
            record.FuelType.ToString(),
            record.Unit.ToString(),
            record.Quantity,
            record.UnitPrice,
            record.Cost.OriginalAmount,
            record.Cost.OriginalCurrency.Value,
            record.Cost.BaseAmount,
            record.IsFullTank,
            record.MissedPreviousFueling,
            record.ConsumptionPer100Km,
            record.StationName,
            record.Notes,
            record.CreatedAtUtc,
            record.UpdatedAtUtc);
    }
}

/// <summary>
/// Command to record a new fueling or EV charging session (including backdated receipts and foreign currencies).
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
/// <param name="FueledAtUtc">The UTC timestamp when fueling took place.</param>
/// <param name="OdometerKm">The odometer reading in whole kilometers.</param>
/// <param name="FuelType">The fuel or energy type dispensed.</param>
/// <param name="Quantity">The dispensed quantity in canonical units (L, kg, or kWh).</param>
/// <param name="OriginalAmount">The total cost paid in <paramref name="OriginalCurrency"/>.</param>
/// <param name="OriginalCurrency">Optional ISO 4217 currency code; defaults to the vehicle's base currency.</param>
/// <param name="BaseAmount">Optional settled amount in the vehicle's base currency (required for foreign currencies).</param>
/// <param name="IsFullTank">Whether the tank/battery was filled to 100%.</param>
/// <param name="MissedPreviousFueling">Whether a previous fueling receipt was missed prior to this entry.</param>
/// <param name="StationName">Optional station name.</param>
/// <param name="Notes">Optional notes.</param>
public sealed record RecordFuelingCommand(
    Guid VehicleId,
    DateTimeOffset FueledAtUtc,
    int OdometerKm,
    string FuelType,
    decimal Quantity,
    decimal OriginalAmount,
    string? OriginalCurrency = null,
    decimal? BaseAmount = null,
    bool IsFullTank = true,
    bool MissedPreviousFueling = false,
    string? StationName = null,
    string? Notes = null) : ICommand<FuelingResponse>;

internal sealed class RecordFuelingValidator : AbstractValidator<RecordFuelingCommand>
{
    public RecordFuelingValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.OdometerKm).InclusiveBetween(0, VehicleErrors.MaxOdometerKm);
        RuleFor(x => x.FuelType)
            .NotEmpty()
            .Must(raw => Enum.TryParse<FuelType>(raw, ignoreCase: true, out FuelType parsed) && Enum.IsDefined(parsed))
            .WithMessage("FuelType must be a valid supported FuelType value.");
        RuleFor(x => x.Quantity).GreaterThan(0m).LessThanOrEqualTo(FuelingErrors.MaxQuantity);
        RuleFor(x => x.OriginalAmount).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(CostErrors.MaxAmount);
        RuleFor(x => x.StationName).MaximumLength(FuelingErrors.MaxStationNameLength);
        RuleFor(x => x.Notes).MaximumLength(FuelingErrors.MaxNotesLength);
    }
}

internal sealed class RecordFuelingCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IFuelingRepository fuelingRepository,
    IOdometerTimelineService timelineService,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RecordFuelingCommand, FuelingResponse>
{
    public async Task<Result<FuelingResponse>> HandleAsync(
        RecordFuelingCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;

        Result<Odometer> odometerResult = Odometer.Create(command.OdometerKm);
        Result<CostEntry> costResult = CostEntry.Create(
            command.OriginalAmount,
            command.OriginalCurrency,
            command.BaseAmount,
            vehicle.BaseCurrency);

        if (odometerResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(odometerResult.Error);
        }

        if (costResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(costResult.Error);
        }

        DateTimeOffset utcFueledAt = command.FueledAtUtc.ToUniversalTime();
        OdometerTimelineBounds bounds = await timelineService.GetBoundsForTimestampAsync(
            vehicle.Id,
            utcFueledAt,
            excludeFuelingId: null,
            cancellationToken);

        Result timelineCheck = OdometerTimelineValidator.Validate(vehicle, odometerResult.Value, bounds);
        if (timelineCheck.IsFailure)
        {
            return Result.Failure<FuelingResponse>(timelineCheck.Error);
        }

        FuelType parsedFuel = Enum.Parse<FuelType>(command.FuelType, ignoreCase: true);
        DateTimeOffset nowUtc = timeProvider.GetUtcNow();

        Result<FuelingRecord> recordResult = FuelingRecord.Create(
            vehicle,
            utcFueledAt,
            odometerResult.Value,
            parsedFuel,
            command.Quantity,
            costResult.Value,
            command.IsFullTank,
            command.MissedPreviousFueling,
            command.StationName,
            command.Notes,
            nowUtc);

        if (recordResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(recordResult.Error);
        }

        FuelingRecord newRecord = recordResult.Value;

        List<FuelingRecord> chain = await fuelingRepository.GetTrackedChainAsync(vehicle.Id, parsedFuel, cancellationToken);
        chain.Add(newRecord);
        FuelConsumptionCalculator.RecalculateAll(chain);

        fuelingRepository.Add(newRecord);
        vehicle.AdvanceOdometerIfHigher(odometerResult.Value);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(FuelingResponse.FromDomain(newRecord));
    }
}

/// <summary>
/// Command to update an existing fueling record and recalculate affected consumption chains and vehicle odometer.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
/// <param name="FuelingId">The fueling record identifier to update.</param>
/// <param name="FueledAtUtc">The updated UTC timestamp.</param>
/// <param name="OdometerKm">The updated odometer reading in kilometers.</param>
/// <param name="FuelType">The updated fuel/energy type.</param>
/// <param name="Quantity">The updated quantity.</param>
/// <param name="OriginalAmount">The updated original amount.</param>
/// <param name="OriginalCurrency">Optional updated currency code.</param>
/// <param name="BaseAmount">Optional updated base-currency amount.</param>
/// <param name="IsFullTank">Updated full-tank flag.</param>
/// <param name="MissedPreviousFueling">Updated missed-previous flag.</param>
/// <param name="StationName">Updated optional station name.</param>
/// <param name="Notes">Updated optional notes.</param>
public sealed record UpdateFuelingCommand(
    Guid VehicleId,
    Guid FuelingId,
    DateTimeOffset FueledAtUtc,
    int OdometerKm,
    string FuelType,
    decimal Quantity,
    decimal OriginalAmount,
    string? OriginalCurrency = null,
    decimal? BaseAmount = null,
    bool IsFullTank = true,
    bool MissedPreviousFueling = false,
    string? StationName = null,
    string? Notes = null) : ICommand<FuelingResponse>;

internal sealed class UpdateFuelingValidator : AbstractValidator<UpdateFuelingCommand>
{
    public UpdateFuelingValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.FuelingId).NotEmpty();
        RuleFor(x => x.OdometerKm).InclusiveBetween(0, VehicleErrors.MaxOdometerKm);
        RuleFor(x => x.FuelType)
            .NotEmpty()
            .Must(raw => Enum.TryParse<FuelType>(raw, ignoreCase: true, out FuelType parsed) && Enum.IsDefined(parsed))
            .WithMessage("FuelType must be a valid supported FuelType value.");
        RuleFor(x => x.Quantity).GreaterThan(0m).LessThanOrEqualTo(FuelingErrors.MaxQuantity);
        RuleFor(x => x.OriginalAmount).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(CostErrors.MaxAmount);
        RuleFor(x => x.StationName).MaximumLength(FuelingErrors.MaxStationNameLength);
        RuleFor(x => x.Notes).MaximumLength(FuelingErrors.MaxNotesLength);
    }
}

internal sealed class UpdateFuelingCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IFuelingRepository fuelingRepository,
    IOdometerTimelineService timelineService,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateFuelingCommand, FuelingResponse>
{
    public async Task<Result<FuelingResponse>> HandleAsync(
        UpdateFuelingCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;

        FuelingRecord? record = await fuelingRepository.GetByIdAsync(vehicle.Id, command.FuelingId, cancellationToken);
        if (record is null)
        {
            return Result.Failure<FuelingResponse>(FuelingErrors.NotFound(command.FuelingId));
        }

        Result<Odometer> odometerResult = Odometer.Create(command.OdometerKm);
        Result<CostEntry> costResult = CostEntry.Create(
            command.OriginalAmount,
            command.OriginalCurrency,
            command.BaseAmount,
            vehicle.BaseCurrency);

        if (odometerResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(odometerResult.Error);
        }

        if (costResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(costResult.Error);
        }

        DateTimeOffset utcFueledAt = command.FueledAtUtc.ToUniversalTime();
        OdometerTimelineBounds bounds = await timelineService.GetBoundsForTimestampAsync(
            vehicle.Id,
            utcFueledAt,
            excludeFuelingId: record.Id,
            cancellationToken);

        Result timelineCheck = OdometerTimelineValidator.Validate(vehicle, odometerResult.Value, bounds);
        if (timelineCheck.IsFailure)
        {
            return Result.Failure<FuelingResponse>(timelineCheck.Error);
        }

        FuelType previousFuelType = record.FuelType;
        FuelType newFuelType = Enum.Parse<FuelType>(command.FuelType, ignoreCase: true);

        Result updateResult = record.Update(
            vehicle,
            utcFueledAt,
            odometerResult.Value,
            newFuelType,
            command.Quantity,
            costResult.Value,
            command.IsFullTank,
            command.MissedPreviousFueling,
            command.StationName,
            command.Notes,
            timeProvider.GetUtcNow());

        if (updateResult.IsFailure)
        {
            return Result.Failure<FuelingResponse>(updateResult.Error);
        }

        // Recalculate new fuel chain (and old fuel chain if FuelType changed on a dual-fuel vehicle)
        List<FuelingRecord> newChain = await fuelingRepository.GetTrackedChainAsync(vehicle.Id, newFuelType, cancellationToken);
        if (!newChain.Contains(record))
        {
            newChain.Add(record);
        }

        FuelConsumptionCalculator.RecalculateAll(newChain);

        if (previousFuelType != newFuelType)
        {
            List<FuelingRecord> oldChain = await fuelingRepository.GetTrackedChainAsync(vehicle.Id, previousFuelType, cancellationToken);
            oldChain.Remove(record);
            FuelConsumptionCalculator.RecalculateAll(oldChain);
        }

        Odometer? maxOtherOdometer = await timelineService.GetHighestRecordedOdometerAsync(
            vehicle.Id,
            excludeFuelingId: record.Id,
            excludeMaintenanceId: null,
            cancellationToken);

        Odometer effectiveHighest = maxOtherOdometer.HasValue && maxOtherOdometer.Value > record.Odometer
            ? maxOtherOdometer.Value
            : record.Odometer;

        vehicle.SyncOdometerFromHistory(effectiveHighest);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(FuelingResponse.FromDomain(record));
    }
}

/// <summary>
/// Command to permanently delete a fueling record, recalculate segment consumption, and synchronize vehicle odometer.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="FuelingId">The fueling record identifier to delete.</param>
public sealed record DeleteFuelingCommand(Guid VehicleId, Guid FuelingId) : ICommand;

internal sealed class DeleteFuelingValidator : AbstractValidator<DeleteFuelingCommand>
{
    public DeleteFuelingValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.FuelingId).NotEmpty();
    }
}

internal sealed class DeleteFuelingCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IFuelingRepository fuelingRepository,
    IOdometerTimelineService timelineService,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteFuelingCommand>
{
    public async Task<Result> HandleAsync(
        DeleteFuelingCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;
        if (vehicle.IsArchived)
        {
            return Result.Failure(VehicleErrors.Archived);
        }

        FuelingRecord? record = await fuelingRepository.GetByIdAsync(vehicle.Id, command.FuelingId, cancellationToken);
        if (record is null)
        {
            return Result.Failure(FuelingErrors.NotFound(command.FuelingId));
        }

        List<FuelingRecord> remainingChain = await fuelingRepository.GetTrackedChainAsync(
            vehicle.Id,
            record.FuelType,
            cancellationToken);

        remainingChain.Remove(record);
        FuelConsumptionCalculator.RecalculateAll(remainingChain);

        Odometer? maxRemainingOdometer = await timelineService.GetHighestRecordedOdometerAsync(
            vehicle.Id,
            excludeFuelingId: record.Id,
            excludeMaintenanceId: null,
            cancellationToken);

        vehicle.SyncOdometerFromHistory(maxRemainingOdometer);
        vehicle.NotifyFuelingRecordDeleted(record.Id, timeProvider.GetUtcNow());
        fuelingRepository.Remove(record);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>
/// Query to retrieve a single fueling record belonging to a vehicle accessible to the caller.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="FuelingId">The fueling record identifier.</param>
public sealed record GetFuelingByIdQuery(Guid VehicleId, Guid FuelingId) : IQuery<FuelingResponse>;

internal sealed class GetFuelingByIdQueryHandler(
    IVehicleAccessService vehicleAccessService,
    IFuelingRepository fuelingRepository) : IQueryHandler<GetFuelingByIdQuery, FuelingResponse>
{
    public async Task<Result<FuelingResponse>> HandleAsync(
        GetFuelingByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        Result access = await vehicleAccessService.AuthorizeAccessAsync(
            query.VehicleId,
            VehicleAccessLevel.Read,
            cancellationToken);

        if (access.IsFailure)
        {
            return Result.Failure<FuelingResponse>(access.Error);
        }

        FuelingResponse? detail = await fuelingRepository.GetDetailAsync(
            query.VehicleId,
            query.FuelingId,
            cancellationToken);

        return detail is null
            ? Result.Failure<FuelingResponse>(FuelingErrors.NotFound(query.FuelingId))
            : Result.Success(detail);
    }
}

/// <summary>
/// Query to retrieve a paginated and filtered history of fueling/charging records for a vehicle.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="Page">The 1-based page number.</param>
/// <param name="PageSize">The number of items per page (<c>1..100</c>).</param>
/// <param name="FuelType">Optional filter by fuel/energy type.</param>
/// <param name="FromUtc">Optional inclusive lower timestamp filter.</param>
/// <param name="ToUtc">Optional inclusive upper timestamp filter.</param>
public sealed record GetFuelingsQuery(
    Guid VehicleId,
    int Page = 1,
    int PageSize = 20,
    string? FuelType = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null) : IQuery<PagedList<FuelingResponse>>;

internal sealed class GetFuelingsValidator : AbstractValidator<GetFuelingsQuery>
{
    public GetFuelingsValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.FuelType)
            .Must(raw => string.IsNullOrWhiteSpace(raw)
                         || (Enum.TryParse<FuelType>(raw, ignoreCase: true, out FuelType parsed) && Enum.IsDefined(parsed)))
            .WithMessage("FuelType filter must be a valid FuelType value when provided.");
    }
}

internal sealed class GetFuelingsQueryHandler(
    IVehicleAccessService vehicleAccessService,
    IFuelingRepository fuelingRepository) : IQueryHandler<GetFuelingsQuery, PagedList<FuelingResponse>>
{
    public async Task<Result<PagedList<FuelingResponse>>> HandleAsync(
        GetFuelingsQuery query,
        CancellationToken cancellationToken = default)
    {
        Result access = await vehicleAccessService.AuthorizeAccessAsync(
            query.VehicleId,
            VehicleAccessLevel.Read,
            cancellationToken);

        if (access.IsFailure)
        {
            return Result.Failure<PagedList<FuelingResponse>>(access.Error);
        }

        FuelType? fuelFilter = string.IsNullOrWhiteSpace(query.FuelType)
            ? null
            : Enum.Parse<FuelType>(query.FuelType, ignoreCase: true);

        PagedList<FuelingResponse> page = await fuelingRepository.GetPageAsync(
            query.VehicleId,
            fuelFilter,
            query.FromUtc?.ToUniversalTime(),
            query.ToUtc?.ToUniversalTime(),
            query.Page,
            query.PageSize,
            cancellationToken);

        return Result.Success(page);
    }
}
