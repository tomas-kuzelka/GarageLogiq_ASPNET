using FluentValidation;
using GarageLogiq.Application.Abstractions.Authorization;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Features.Maintenance;

/// <summary>
/// Input model representing a single part or labor line item when creating or updating a maintenance record.
/// </summary>
/// <param name="Name">The part or labor description.</param>
/// <param name="OriginalAmount">The cost of the item in the record's original currency.</param>
/// <param name="PartNumber">Optional OEM or aftermarket part code.</param>
public sealed record MaintenanceItemInput(
    string Name,
    decimal OriginalAmount,
    string? PartNumber = null);

/// <summary>
/// Read-model representation of an individual spare part or labor item on a maintenance record.
/// </summary>
/// <param name="Id">The unique item identifier.</param>
/// <param name="Name">The part or labor description.</param>
/// <param name="OriginalAmount">The item cost in the parent record's <c>OriginalCurrency</c>.</param>
/// <param name="PartNumber">Optional OEM or aftermarket part code.</param>
/// <param name="SortOrder">The 0-based order of the item.</param>
public sealed record MaintenanceItemResponse(
    Guid Id,
    string Name,
    decimal OriginalAmount,
    string? PartNumber,
    int SortOrder);

/// <summary>
/// Lightweight summary read-model representing a maintenance record in paginated list views.
/// </summary>
/// <param name="Id">The maintenance record identifier.</param>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="CompletedReminderId">Optional linked reminder identifier.</param>
/// <param name="PerformedOn">The calendar date when the maintenance was performed.</param>
/// <param name="OdometerKm">The odometer reading at service in kilometers.</param>
/// <param name="Category">The maintenance category.</param>
/// <param name="Title">The short summary title.</param>
/// <param name="OriginalAmount">The total cost in <paramref name="OriginalCurrency"/>.</param>
/// <param name="OriginalCurrency">The 3-letter ISO currency code of the payment.</param>
/// <param name="BaseAmount">The settled total cost in the vehicle's base currency.</param>
/// <param name="WorkshopName">Optional workshop or mechanic name.</param>
/// <param name="ItemCount">The number of itemized part/labor entries attached to the record.</param>
public sealed record MaintenanceSummaryResponse(
    Guid Id,
    Guid VehicleId,
    Guid? CompletedReminderId,
    DateOnly PerformedOn,
    int OdometerKm,
    string Category,
    string Title,
    decimal OriginalAmount,
    string OriginalCurrency,
    decimal BaseAmount,
    string? WorkshopName,
    int ItemCount);

/// <summary>
/// Detailed read-model representation of a maintenance record including all itemized parts and labor entries.
/// </summary>
/// <param name="Id">The maintenance record identifier.</param>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="CompletedReminderId">Optional linked reminder identifier.</param>
/// <param name="PerformedOn">The calendar date when the maintenance was performed.</param>
/// <param name="OdometerKm">The odometer reading at service in kilometers.</param>
/// <param name="Category">The maintenance category.</param>
/// <param name="Title">The short summary title.</param>
/// <param name="OriginalAmount">The total cost in <paramref name="OriginalCurrency"/>.</param>
/// <param name="OriginalCurrency">The 3-letter ISO currency code of the payment.</param>
/// <param name="BaseAmount">The settled total cost in the vehicle's base currency.</param>
/// <param name="WorkshopName">Optional workshop or mechanic name.</param>
/// <param name="Notes">Optional detailed notes.</param>
/// <param name="Items">Ordered list of itemized parts and labor entries.</param>
/// <param name="CreatedAtUtc">The UTC creation timestamp.</param>
/// <param name="UpdatedAtUtc">The UTC last-modification timestamp, if modified.</param>
public sealed record MaintenanceDetailResponse(
    Guid Id,
    Guid VehicleId,
    Guid? CompletedReminderId,
    DateOnly PerformedOn,
    int OdometerKm,
    string Category,
    string Title,
    decimal OriginalAmount,
    string OriginalCurrency,
    decimal BaseAmount,
    string? WorkshopName,
    string? Notes,
    IReadOnlyList<MaintenanceItemResponse> Items,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc)
{
    /// <summary>Maps a domain <see cref="MaintenanceRecord"/> entity to a <see cref="MaintenanceDetailResponse"/>.</summary>
    /// <param name="record">The domain maintenance record.</param>
    /// <returns>A mapped <see cref="MaintenanceDetailResponse"/>.</returns>
    public static MaintenanceDetailResponse FromDomain(MaintenanceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        List<MaintenanceItemResponse> items = record.Items
            .OrderBy(i => i.SortOrder)
            .Select(i => new MaintenanceItemResponse(
                i.Id,
                i.Name,
                i.OriginalAmount,
                i.PartNumber,
                i.SortOrder))
            .ToList();

        return new MaintenanceDetailResponse(
            record.Id,
            record.VehicleId,
            record.CompletedReminderId,
            record.PerformedOn,
            record.Odometer.Kilometers,
            record.Category.ToString(),
            record.Title,
            record.Cost.OriginalAmount,
            record.Cost.OriginalCurrency.Value,
            record.Cost.BaseAmount,
            record.WorkshopName,
            record.Notes,
            items,
            record.CreatedAtUtc,
            record.UpdatedAtUtc);
    }
}

/// <summary>
/// Command to record a new maintenance or service operation on a vehicle.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
/// <param name="PerformedOn">The calendar date when the maintenance took place.</param>
/// <param name="OdometerKm">The odometer reading in kilometers.</param>
/// <param name="Category">The maintenance category name.</param>
/// <param name="Title">The short summary title of the maintenance operation.</param>
/// <param name="OriginalAmount">Optional lump-sum total; required when <paramref name="Items"/> is empty.</param>
/// <param name="OriginalCurrency">Optional ISO 4217 currency code; defaults to vehicle base currency.</param>
/// <param name="BaseAmount">Optional settled amount in the vehicle's base currency (required for foreign currencies).</param>
/// <param name="WorkshopName">Optional workshop or mechanic name.</param>
/// <param name="Notes">Optional detailed notes.</param>
/// <param name="Items">Optional list of itemized parts and labor entries.</param>
/// <param name="CompletedReminderId">Optional identifier of a maintenance reminder fulfilled by this service.</param>
public sealed record RecordMaintenanceCommand(
    Guid VehicleId,
    DateOnly PerformedOn,
    int OdometerKm,
    string Category,
    string Title,
    decimal? OriginalAmount = null,
    string? OriginalCurrency = null,
    decimal? BaseAmount = null,
    string? WorkshopName = null,
    string? Notes = null,
    IReadOnlyList<MaintenanceItemInput>? Items = null,
    Guid? CompletedReminderId = null) : ICommand<MaintenanceDetailResponse>;

internal sealed class RecordMaintenanceValidator : AbstractValidator<RecordMaintenanceCommand>
{
    public RecordMaintenanceValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.OdometerKm).InclusiveBetween(0, VehicleErrors.MaxOdometerKm);
        RuleFor(x => x.Category)
            .NotEmpty()
            .Must(BeValidCategory)
            .WithMessage("Category must be a valid MaintenanceCategory value.");
        RuleFor(x => x.Title).NotEmpty().MaximumLength(MaintenanceErrors.MaxTitleLength);
        RuleFor(x => x.OriginalAmount)
            .NotNull()
            .When(x => x.Items is null || x.Items.Count == 0)
            .WithMessage("OriginalAmount is required when Items is empty.");
        RuleFor(x => x.OriginalAmount)
            .InclusiveBetween(0m, CostErrors.MaxAmount)
            .When(x => x.OriginalAmount.HasValue);
        RuleFor(x => x.WorkshopName).MaximumLength(MaintenanceErrors.MaxWorkshopNameLength);
        RuleFor(x => x.Notes).MaximumLength(MaintenanceErrors.MaxNotesLength);

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.Name).NotEmpty().MaximumLength(MaintenanceErrors.MaxItemNameLength);
            item.RuleFor(i => i.OriginalAmount).InclusiveBetween(0m, CostErrors.MaxAmount);
            item.RuleFor(i => i.PartNumber).MaximumLength(MaintenanceErrors.MaxPartNumberLength);
        });
    }

    private static bool BeValidCategory(string? raw) =>
        Enum.TryParse<MaintenanceCategory>(raw, ignoreCase: true, out MaintenanceCategory parsed)
        && Enum.IsDefined(parsed);
}

internal sealed class RecordMaintenanceCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IMaintenanceRepository maintenanceRepository,
    IReminderRepository reminderRepository,
    IOdometerTimelineService timelineService,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RecordMaintenanceCommand, MaintenanceDetailResponse>
{
    public async Task<Result<MaintenanceDetailResponse>> HandleAsync(
        RecordMaintenanceCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;

        Result<Odometer> odometerResult = Odometer.Create(command.OdometerKm);
        if (odometerResult.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(odometerResult.Error);
        }

        OdometerTimelineBounds bounds = await timelineService.GetBoundsForDateAsync(
            vehicle.Id,
            command.PerformedOn,
            excludeMaintenanceId: null,
            cancellationToken);

        Result timelineCheck = OdometerTimelineValidator.Validate(vehicle, odometerResult.Value, bounds);
        if (timelineCheck.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(timelineCheck.Error);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        DateOnly todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);

        MaintenanceReminder? linkedReminder = null;
        if (command.CompletedReminderId.HasValue)
        {
            linkedReminder = await reminderRepository.GetByIdAsync(
                vehicle.Id,
                command.CompletedReminderId.Value,
                cancellationToken);

            if (linkedReminder is null)
            {
                return Result.Failure<MaintenanceDetailResponse>(
                    ReminderErrors.NotFound(command.CompletedReminderId.Value));
            }

            if (linkedReminder.IsCompleted)
            {
                return Result.Failure<MaintenanceDetailResponse>(ReminderErrors.AlreadyCompleted);
            }
        }

        MaintenanceCategory category = Enum.Parse<MaintenanceCategory>(command.Category, ignoreCase: true);

        List<MaintenanceItemDraft>? drafts = command.Items?
            .Select(i => new MaintenanceItemDraft(i.Name, i.OriginalAmount, i.PartNumber))
            .ToList();

        Result<MaintenanceRecord> recordResult = MaintenanceRecord.Create(
            vehicle,
            command.PerformedOn,
            odometerResult.Value,
            category,
            command.Title,
            command.OriginalAmount,
            command.OriginalCurrency,
            command.BaseAmount,
            command.WorkshopName,
            command.Notes,
            drafts,
            command.CompletedReminderId,
            todayUtc);

        if (recordResult.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(recordResult.Error);
        }

        if (linkedReminder is not null)
        {
            Result<MaintenanceReminder?> reminderCompletion = linkedReminder.Complete(
                command.PerformedOn,
                odometerResult.Value,
                nowUtc);

            if (reminderCompletion.IsFailure)
            {
                return Result.Failure<MaintenanceDetailResponse>(reminderCompletion.Error);
            }

            if (reminderCompletion.Value is not null)
            {
                reminderRepository.Add(reminderCompletion.Value);
            }
        }

        MaintenanceRecord record = recordResult.Value;
        maintenanceRepository.Add(record);
        vehicle.AdvanceOdometerIfHigher(odometerResult.Value);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(MaintenanceDetailResponse.FromDomain(record));
    }
}

/// <summary>
/// Command to update an existing maintenance record, replace its line items, and synchronize vehicle odometer.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="RecordId">The maintenance record identifier to update.</param>
/// <param name="PerformedOn">The updated calendar date.</param>
/// <param name="OdometerKm">The updated odometer reading in kilometers.</param>
/// <param name="Category">The updated maintenance category.</param>
/// <param name="Title">The updated summary title.</param>
/// <param name="OriginalAmount">Optional updated lump-sum total.</param>
/// <param name="OriginalCurrency">Optional updated currency code.</param>
/// <param name="BaseAmount">Optional updated base-currency amount.</param>
/// <param name="WorkshopName">Updated optional workshop name.</param>
/// <param name="Notes">Updated optional notes.</param>
/// <param name="Items">Updated optional list of itemized parts and labor entries.</param>
public sealed record UpdateMaintenanceCommand(
    Guid VehicleId,
    Guid RecordId,
    DateOnly PerformedOn,
    int OdometerKm,
    string Category,
    string Title,
    decimal? OriginalAmount = null,
    string? OriginalCurrency = null,
    decimal? BaseAmount = null,
    string? WorkshopName = null,
    string? Notes = null,
    IReadOnlyList<MaintenanceItemInput>? Items = null) : ICommand<MaintenanceDetailResponse>;

internal sealed class UpdateMaintenanceValidator : AbstractValidator<UpdateMaintenanceCommand>
{
    public UpdateMaintenanceValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.RecordId).NotEmpty();
        RuleFor(x => x.OdometerKm).InclusiveBetween(0, VehicleErrors.MaxOdometerKm);
        RuleFor(x => x.Category)
            .NotEmpty()
            .Must(raw => Enum.TryParse<MaintenanceCategory>(raw, ignoreCase: true, out MaintenanceCategory parsed)
                         && Enum.IsDefined(parsed))
            .WithMessage("Category must be a valid MaintenanceCategory value.");
        RuleFor(x => x.Title).NotEmpty().MaximumLength(MaintenanceErrors.MaxTitleLength);
        RuleFor(x => x.OriginalAmount)
            .NotNull()
            .When(x => x.Items is null || x.Items.Count == 0)
            .WithMessage("OriginalAmount is required when Items is empty.");
        RuleFor(x => x.OriginalAmount)
            .InclusiveBetween(0m, CostErrors.MaxAmount)
            .When(x => x.OriginalAmount.HasValue);
        RuleFor(x => x.WorkshopName).MaximumLength(MaintenanceErrors.MaxWorkshopNameLength);
        RuleFor(x => x.Notes).MaximumLength(MaintenanceErrors.MaxNotesLength);

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.Name).NotEmpty().MaximumLength(MaintenanceErrors.MaxItemNameLength);
            item.RuleFor(i => i.OriginalAmount).InclusiveBetween(0m, CostErrors.MaxAmount);
            item.RuleFor(i => i.PartNumber).MaximumLength(MaintenanceErrors.MaxPartNumberLength);
        });
    }
}

internal sealed class UpdateMaintenanceCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IMaintenanceRepository maintenanceRepository,
    IOdometerTimelineService timelineService,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateMaintenanceCommand, MaintenanceDetailResponse>
{
    public async Task<Result<MaintenanceDetailResponse>> HandleAsync(
        UpdateMaintenanceCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;

        MaintenanceRecord? record = await maintenanceRepository.GetByIdWithItemsAsync(
            vehicle.Id,
            command.RecordId,
            cancellationToken);

        if (record is null)
        {
            return Result.Failure<MaintenanceDetailResponse>(MaintenanceErrors.NotFound(command.RecordId));
        }

        Result<Odometer> odometerResult = Odometer.Create(command.OdometerKm);
        if (odometerResult.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(odometerResult.Error);
        }

        OdometerTimelineBounds bounds = await timelineService.GetBoundsForDateAsync(
            vehicle.Id,
            command.PerformedOn,
            excludeMaintenanceId: record.Id,
            cancellationToken);

        Result timelineCheck = OdometerTimelineValidator.Validate(vehicle, odometerResult.Value, bounds);
        if (timelineCheck.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(timelineCheck.Error);
        }

        MaintenanceCategory category = Enum.Parse<MaintenanceCategory>(command.Category, ignoreCase: true);
        DateOnly todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        List<MaintenanceItemDraft>? drafts = command.Items?
            .Select(i => new MaintenanceItemDraft(i.Name, i.OriginalAmount, i.PartNumber))
            .ToList();

        Result updateResult = record.Update(
            vehicle,
            command.PerformedOn,
            odometerResult.Value,
            category,
            command.Title,
            command.OriginalAmount,
            command.OriginalCurrency,
            command.BaseAmount,
            command.WorkshopName,
            command.Notes,
            drafts,
            todayUtc);

        if (updateResult.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(updateResult.Error);
        }

        Odometer? maxOtherOdometer = await timelineService.GetHighestRecordedOdometerAsync(
            vehicle.Id,
            excludeFuelingId: null,
            excludeMaintenanceId: record.Id,
            cancellationToken);

        Odometer effectiveHighest = maxOtherOdometer.HasValue && maxOtherOdometer.Value > record.Odometer
            ? maxOtherOdometer.Value
            : record.Odometer;

        vehicle.SyncOdometerFromHistory(effectiveHighest);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(MaintenanceDetailResponse.FromDomain(record));
    }
}

/// <summary>
/// Command to permanently delete a maintenance record and synchronize vehicle odometer.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="RecordId">The maintenance record identifier to delete.</param>
public sealed record DeleteMaintenanceCommand(Guid VehicleId, Guid RecordId) : ICommand;

internal sealed class DeleteMaintenanceValidator : AbstractValidator<DeleteMaintenanceCommand>
{
    public DeleteMaintenanceValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.RecordId).NotEmpty();
    }
}

internal sealed class DeleteMaintenanceCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IMaintenanceRepository maintenanceRepository,
    IOdometerTimelineService timelineService,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteMaintenanceCommand>
{
    public async Task<Result> HandleAsync(
        DeleteMaintenanceCommand command,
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

        MaintenanceRecord? record = await maintenanceRepository.GetByIdWithItemsAsync(
            vehicle.Id,
            command.RecordId,
            cancellationToken);

        if (record is null)
        {
            return Result.Failure(MaintenanceErrors.NotFound(command.RecordId));
        }

        Odometer? maxRemainingOdometer = await timelineService.GetHighestRecordedOdometerAsync(
            vehicle.Id,
            excludeFuelingId: null,
            excludeMaintenanceId: record.Id,
            cancellationToken);

        vehicle.SyncOdometerFromHistory(maxRemainingOdometer);
        vehicle.NotifyMaintenanceRecordDeleted(record.Id, timeProvider.GetUtcNow());
        maintenanceRepository.Remove(record);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>
/// Query to retrieve detailed information (including line items) for a single maintenance record.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="RecordId">The maintenance record identifier.</param>
public sealed record GetMaintenanceByIdQuery(Guid VehicleId, Guid RecordId) : IQuery<MaintenanceDetailResponse>;

internal sealed class GetMaintenanceByIdQueryHandler(
    IVehicleAccessService vehicleAccessService,
    IMaintenanceRepository maintenanceRepository) : IQueryHandler<GetMaintenanceByIdQuery, MaintenanceDetailResponse>
{
    public async Task<Result<MaintenanceDetailResponse>> HandleAsync(
        GetMaintenanceByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        Result access = await vehicleAccessService.AuthorizeAccessAsync(
            query.VehicleId,
            VehicleAccessLevel.Read,
            cancellationToken);

        if (access.IsFailure)
        {
            return Result.Failure<MaintenanceDetailResponse>(access.Error);
        }

        MaintenanceDetailResponse? detail = await maintenanceRepository.GetDetailAsync(
            query.VehicleId,
            query.RecordId,
            cancellationToken);

        return detail is null
            ? Result.Failure<MaintenanceDetailResponse>(MaintenanceErrors.NotFound(query.RecordId))
            : Result.Success(detail);
    }
}

/// <summary>
/// Query to retrieve a paginated, filtered, and sorted history of maintenance records for a vehicle.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="Page">The 1-based page number.</param>
/// <param name="PageSize">The number of items per page (<c>1..100</c>).</param>
/// <param name="Category">Optional maintenance category filter.</param>
/// <param name="FromDate">Optional inclusive start date filter.</param>
/// <param name="ToDate">Optional inclusive end date filter.</param>
/// <param name="Search">Optional substring search across title, workshop name, and notes.</param>
/// <param name="SortBy">Optional sort field (<c>Date</c>, <c>Odometer</c>, <c>Cost</c>).</param>
/// <param name="SortDescending">Whether to sort in descending order (defaults to <see langword="true"/>).</param>
public sealed record GetMaintenanceListQuery(
    Guid VehicleId,
    int Page = 1,
    int PageSize = 20,
    string? Category = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Search = null,
    string? SortBy = null,
    bool SortDescending = true) : IQuery<PagedList<MaintenanceSummaryResponse>>;

internal sealed class GetMaintenanceListValidator : AbstractValidator<GetMaintenanceListQuery>
{
    public GetMaintenanceListValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(120);
        RuleFor(x => x.Category)
            .Must(raw => string.IsNullOrWhiteSpace(raw)
                         || (Enum.TryParse<MaintenanceCategory>(raw, ignoreCase: true, out MaintenanceCategory parsed)
                             && Enum.IsDefined(parsed)))
            .WithMessage("Category filter must be a valid MaintenanceCategory value when provided.");
        RuleFor(x => x.SortBy)
            .Must(raw => string.IsNullOrWhiteSpace(raw)
                         || (Enum.TryParse<MaintenanceSortField>(raw, ignoreCase: true, out MaintenanceSortField s)
                             && Enum.IsDefined(s)))
            .WithMessage("SortBy must be one of: Date, Odometer, Cost.");
    }
}

internal sealed class GetMaintenanceListQueryHandler(
    IVehicleAccessService vehicleAccessService,
    IMaintenanceRepository maintenanceRepository) : IQueryHandler<GetMaintenanceListQuery, PagedList<MaintenanceSummaryResponse>>
{
    public async Task<Result<PagedList<MaintenanceSummaryResponse>>> HandleAsync(
        GetMaintenanceListQuery query,
        CancellationToken cancellationToken = default)
    {
        Result access = await vehicleAccessService.AuthorizeAccessAsync(
            query.VehicleId,
            VehicleAccessLevel.Read,
            cancellationToken);

        if (access.IsFailure)
        {
            return Result.Failure<PagedList<MaintenanceSummaryResponse>>(access.Error);
        }

        MaintenanceCategory? categoryFilter = string.IsNullOrWhiteSpace(query.Category)
            ? null
            : Enum.Parse<MaintenanceCategory>(query.Category, ignoreCase: true);

        MaintenanceSortField sortField = string.IsNullOrWhiteSpace(query.SortBy)
            ? MaintenanceSortField.Date
            : Enum.Parse<MaintenanceSortField>(query.SortBy, ignoreCase: true);

        PagedList<MaintenanceSummaryResponse> page = await maintenanceRepository.GetPageAsync(
            query.VehicleId,
            categoryFilter,
            query.FromDate,
            query.ToDate,
            query.Search,
            sortField,
            query.SortDescending,
            query.Page,
            query.PageSize,
            cancellationToken);

        return Result.Success(page);
    }
}
