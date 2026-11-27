using FluentValidation;
using GarageLogiq.Application.Abstractions.Authorization;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Features.Reminders;

/// <summary>
/// Read-model representation of a <see cref="MaintenanceReminder"/> including its dynamically evaluated urgency status.
/// </summary>
/// <param name="Id">The unique reminder identifier.</param>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="Title">The short description of the scheduled service.</param>
/// <param name="Category">The maintenance category.</param>
/// <param name="DueAtOdometerKm">Optional target odometer reading in kilometers.</param>
/// <param name="DueOnDate">Optional target calendar date.</param>
/// <param name="IntervalKilometers">Optional recurring mileage interval in kilometers.</param>
/// <param name="IntervalMonths">Optional recurring calendar interval in months.</param>
/// <param name="IsRecurring">Indicates whether completing this reminder automatically schedules the next cycle.</param>
/// <param name="Status">Evaluated status (<c>Upcoming</c>, <c>DueSoon</c>, <c>Overdue</c>, or <c>Completed</c>).</param>
/// <param name="RemainingKilometers">Kilometers remaining until <paramref name="DueAtOdometerKm"/> (negative when overdue).</param>
/// <param name="RemainingDays">Calendar days remaining until <paramref name="DueOnDate"/> (negative when overdue).</param>
/// <param name="IsCompleted">Indicates whether this reminder has been fulfilled.</param>
/// <param name="CompletedAtUtc">The UTC timestamp when fulfilled, if completed.</param>
/// <param name="CompletedAtOdometerKm">The odometer reading when fulfilled, if completed.</param>
/// <param name="Notes">Optional notes.</param>
/// <param name="CreatedAtUtc">The UTC creation timestamp.</param>
public sealed record ReminderResponse(
    Guid Id,
    Guid VehicleId,
    string Title,
    string Category,
    int? DueAtOdometerKm,
    DateOnly? DueOnDate,
    int? IntervalKilometers,
    int? IntervalMonths,
    bool IsRecurring,
    string Status,
    int? RemainingKilometers,
    int? RemainingDays,
    bool IsCompleted,
    DateTimeOffset? CompletedAtUtc,
    int? CompletedAtOdometerKm,
    string? Notes,
    DateTimeOffset CreatedAtUtc)
{
    /// <summary>
    /// Maps a <see cref="MaintenanceReminder"/> entity to a <see cref="ReminderResponse"/> evaluated against
    /// <paramref name="currentOdometer"/> and <paramref name="todayUtc"/>.
    /// </summary>
    /// <param name="reminder">The domain reminder entity.</param>
    /// <param name="currentOdometer">The vehicle's current odometer reading.</param>
    /// <param name="todayUtc">The current UTC calendar date.</param>
    /// <returns>An evaluated <see cref="ReminderResponse"/>.</returns>
    public static ReminderResponse FromDomain(
        MaintenanceReminder reminder,
        Odometer currentOdometer,
        DateOnly todayUtc)
    {
        ArgumentNullException.ThrowIfNull(reminder);

        ReminderStatus status = reminder.EvaluateStatus(currentOdometer, todayUtc);

        int? remainingKm = !reminder.IsCompleted && reminder.DueAtOdometer.HasValue
            ? reminder.DueAtOdometer.Value.Kilometers - currentOdometer.Kilometers
            : null;

        int? remainingDays = !reminder.IsCompleted && reminder.DueOnDate.HasValue
            ? reminder.DueOnDate.Value.DayNumber - todayUtc.DayNumber
            : null;

        return new ReminderResponse(
            reminder.Id,
            reminder.VehicleId,
            reminder.Title,
            reminder.Category.ToString(),
            reminder.DueAtOdometer?.Kilometers,
            reminder.DueOnDate,
            reminder.IntervalKilometers,
            reminder.IntervalMonths,
            reminder.IsRecurring,
            status.ToString(),
            remainingKm,
            remainingDays,
            reminder.IsCompleted,
            reminder.CompletedAtUtc,
            reminder.CompletedAtOdometer?.Kilometers,
            reminder.Notes,
            reminder.CreatedAtUtc);
    }
}

/// <summary>
/// Response returned when manually completing a reminder, including any newly generated recurring reminder.
/// </summary>
/// <param name="CompletedReminder">The fulfilled reminder.</param>
/// <param name="NextScheduledReminder">The newly scheduled next-cycle reminder when recurring; otherwise <see langword="null"/>.</param>
public sealed record CompleteReminderResponse(
    ReminderResponse CompletedReminder,
    ReminderResponse? NextScheduledReminder);

/// <summary>
/// Command to create a one-time or recurring maintenance reminder on a vehicle.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
/// <param name="Title">The short description of the scheduled service.</param>
/// <param name="Category">The maintenance category.</param>
/// <param name="DueAtOdometerKm">Optional target odometer reading in kilometers.</param>
/// <param name="DueOnDate">Optional target calendar date.</param>
/// <param name="IntervalKilometers">Optional recurring mileage interval in kilometers.</param>
/// <param name="IntervalMonths">Optional recurring calendar interval in months.</param>
/// <param name="Notes">Optional notes.</param>
public sealed record CreateReminderCommand(
    Guid VehicleId,
    string Title,
    string Category,
    int? DueAtOdometerKm = null,
    DateOnly? DueOnDate = null,
    int? IntervalKilometers = null,
    int? IntervalMonths = null,
    string? Notes = null) : ICommand<ReminderResponse>;

internal sealed class CreateReminderValidator : AbstractValidator<CreateReminderCommand>
{
    public CreateReminderValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ReminderErrors.MaxTitleLength);
        RuleFor(x => x.Category)
            .NotEmpty()
            .Must(raw => Enum.TryParse<MaintenanceCategory>(raw, ignoreCase: true, out MaintenanceCategory parsed)
                         && Enum.IsDefined(parsed))
            .WithMessage("Category must be a valid MaintenanceCategory value.");
        RuleFor(x => x.DueAtOdometerKm)
            .InclusiveBetween(0, VehicleErrors.MaxOdometerKm)
            .When(x => x.DueAtOdometerKm.HasValue);
        RuleFor(x => x.IntervalKilometers)
            .InclusiveBetween(1, ReminderErrors.MaxIntervalKilometers)
            .When(x => x.IntervalKilometers.HasValue);
        RuleFor(x => x.IntervalMonths)
            .InclusiveBetween(1, ReminderErrors.MaxIntervalMonths)
            .When(x => x.IntervalMonths.HasValue);
        RuleFor(x => x)
            .Must(x => x.DueAtOdometerKm.HasValue || x.DueOnDate.HasValue
                       || x.IntervalKilometers.HasValue || x.IntervalMonths.HasValue)
            .WithName("DueTrigger")
            .WithMessage("At least one due target or recurrence interval (km or date/months) must be specified.");
        RuleFor(x => x.Notes).MaximumLength(ReminderErrors.MaxNotesLength);
    }
}

internal sealed class CreateReminderCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IReminderRepository reminderRepository,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateReminderCommand, ReminderResponse>
{
    public async Task<Result<ReminderResponse>> HandleAsync(
        CreateReminderCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<ReminderResponse>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;

        Odometer? dueOdometer = null;
        if (command.DueAtOdometerKm.HasValue)
        {
            Result<Odometer> odoResult = Odometer.Create(command.DueAtOdometerKm.Value);
            if (odoResult.IsFailure)
            {
                return Result.Failure<ReminderResponse>(odoResult.Error);
            }

            dueOdometer = odoResult.Value;
        }

        DateOnly todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        MaintenanceCategory category = Enum.Parse<MaintenanceCategory>(command.Category, ignoreCase: true);

        Result<MaintenanceReminder> reminderResult = MaintenanceReminder.Create(
            vehicle,
            command.Title,
            category,
            dueOdometer,
            command.DueOnDate,
            command.IntervalKilometers,
            command.IntervalMonths,
            command.Notes,
            todayUtc);

        if (reminderResult.IsFailure)
        {
            return Result.Failure<ReminderResponse>(reminderResult.Error);
        }

        reminderRepository.Add(reminderResult.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(ReminderResponse.FromDomain(reminderResult.Value, vehicle.CurrentOdometer, todayUtc));
    }
}

/// <summary>
/// Command to update an active maintenance reminder.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="ReminderId">The reminder identifier to update.</param>
/// <param name="Title">The updated title.</param>
/// <param name="Category">The updated maintenance category.</param>
/// <param name="DueAtOdometerKm">Updated optional target odometer in kilometers.</param>
/// <param name="DueOnDate">Updated optional target calendar date.</param>
/// <param name="IntervalKilometers">Updated optional recurring kilometer interval.</param>
/// <param name="IntervalMonths">Updated optional recurring month interval.</param>
/// <param name="Notes">Updated optional notes.</param>
public sealed record UpdateReminderCommand(
    Guid VehicleId,
    Guid ReminderId,
    string Title,
    string Category,
    int? DueAtOdometerKm = null,
    DateOnly? DueOnDate = null,
    int? IntervalKilometers = null,
    int? IntervalMonths = null,
    string? Notes = null) : ICommand<ReminderResponse>;

internal sealed class UpdateReminderValidator : AbstractValidator<UpdateReminderCommand>
{
    public UpdateReminderValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.ReminderId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ReminderErrors.MaxTitleLength);
        RuleFor(x => x.Category)
            .NotEmpty()
            .Must(raw => Enum.TryParse<MaintenanceCategory>(raw, ignoreCase: true, out MaintenanceCategory parsed)
                         && Enum.IsDefined(parsed))
            .WithMessage("Category must be a valid MaintenanceCategory value.");
        RuleFor(x => x.DueAtOdometerKm)
            .InclusiveBetween(0, VehicleErrors.MaxOdometerKm)
            .When(x => x.DueAtOdometerKm.HasValue);
        RuleFor(x => x.IntervalKilometers)
            .InclusiveBetween(1, ReminderErrors.MaxIntervalKilometers)
            .When(x => x.IntervalKilometers.HasValue);
        RuleFor(x => x.IntervalMonths)
            .InclusiveBetween(1, ReminderErrors.MaxIntervalMonths)
            .When(x => x.IntervalMonths.HasValue);
        RuleFor(x => x)
            .Must(x => x.DueAtOdometerKm.HasValue || x.DueOnDate.HasValue
                       || x.IntervalKilometers.HasValue || x.IntervalMonths.HasValue)
            .WithName("DueTrigger")
            .WithMessage("At least one due target or recurrence interval must be specified.");
        RuleFor(x => x.Notes).MaximumLength(ReminderErrors.MaxNotesLength);
    }
}

internal sealed class UpdateReminderCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IReminderRepository reminderRepository,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateReminderCommand, ReminderResponse>
{
    public async Task<Result<ReminderResponse>> HandleAsync(
        UpdateReminderCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<ReminderResponse>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;
        MaintenanceReminder? reminder = await reminderRepository.GetByIdAsync(
            vehicle.Id,
            command.ReminderId,
            cancellationToken);

        if (reminder is null)
        {
            return Result.Failure<ReminderResponse>(ReminderErrors.NotFound(command.ReminderId));
        }

        Odometer? dueOdometer = null;
        if (command.DueAtOdometerKm.HasValue)
        {
            Result<Odometer> odoResult = Odometer.Create(command.DueAtOdometerKm.Value);
            if (odoResult.IsFailure)
            {
                return Result.Failure<ReminderResponse>(odoResult.Error);
            }

            dueOdometer = odoResult.Value;
        }

        DateOnly todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        MaintenanceCategory category = Enum.Parse<MaintenanceCategory>(command.Category, ignoreCase: true);

        Result updateResult = reminder.Update(
            vehicle,
            command.Title,
            category,
            dueOdometer,
            command.DueOnDate,
            command.IntervalKilometers,
            command.IntervalMonths,
            command.Notes,
            todayUtc);

        if (updateResult.IsFailure)
        {
            return Result.Failure<ReminderResponse>(updateResult.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(ReminderResponse.FromDomain(reminder, vehicle.CurrentOdometer, todayUtc));
    }
}

/// <summary>
/// Command to manually mark a maintenance reminder as completed and automatically schedule its next recurring cycle.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="ReminderId">The reminder identifier to complete.</param>
/// <param name="CompletedOnDate">Optional completion date; defaults to today UTC.</param>
/// <param name="CompletedAtOdometerKm">Optional odometer at completion; defaults to the vehicle's current odometer.</param>
public sealed record CompleteReminderCommand(
    Guid VehicleId,
    Guid ReminderId,
    DateOnly? CompletedOnDate = null,
    int? CompletedAtOdometerKm = null) : ICommand<CompleteReminderResponse>;

internal sealed class CompleteReminderValidator : AbstractValidator<CompleteReminderCommand>
{
    public CompleteReminderValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.ReminderId).NotEmpty();
        RuleFor(x => x.CompletedAtOdometerKm)
            .InclusiveBetween(0, VehicleErrors.MaxOdometerKm)
            .When(x => x.CompletedAtOdometerKm.HasValue);
    }
}

internal sealed class CompleteReminderCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IReminderRepository reminderRepository,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CompleteReminderCommand, CompleteReminderResponse>
{
    public async Task<Result<CompleteReminderResponse>> HandleAsync(
        CompleteReminderCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            command.VehicleId,
            VehicleAccessLevel.Write,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<CompleteReminderResponse>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;
        if (vehicle.IsArchived)
        {
            return Result.Failure<CompleteReminderResponse>(VehicleErrors.Archived);
        }

        MaintenanceReminder? reminder = await reminderRepository.GetByIdAsync(
            vehicle.Id,
            command.ReminderId,
            cancellationToken);

        if (reminder is null)
        {
            return Result.Failure<CompleteReminderResponse>(ReminderErrors.NotFound(command.ReminderId));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        DateOnly todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        DateOnly effectiveDate = command.CompletedOnDate ?? todayUtc;

        Odometer effectiveOdometer = vehicle.CurrentOdometer;
        if (command.CompletedAtOdometerKm.HasValue)
        {
            Result<Odometer> odoResult = Odometer.Create(command.CompletedAtOdometerKm.Value);
            if (odoResult.IsFailure)
            {
                return Result.Failure<CompleteReminderResponse>(odoResult.Error);
            }

            effectiveOdometer = odoResult.Value;
        }

        Result<MaintenanceReminder?> completion = reminder.Complete(effectiveDate, effectiveOdometer, nowUtc);
        if (completion.IsFailure)
        {
            return Result.Failure<CompleteReminderResponse>(completion.Error);
        }

        vehicle.AdvanceOdometerIfHigher(effectiveOdometer);

        MaintenanceReminder? nextCycle = completion.Value;
        if (nextCycle is not null)
        {
            reminderRepository.Add(nextCycle);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        ReminderResponse completedDto = ReminderResponse.FromDomain(reminder, vehicle.CurrentOdometer, todayUtc);
        ReminderResponse? nextDto = nextCycle is null
            ? null
            : ReminderResponse.FromDomain(nextCycle, vehicle.CurrentOdometer, todayUtc);

        return Result.Success(new CompleteReminderResponse(completedDto, nextDto));
    }
}

/// <summary>
/// Command to delete a maintenance reminder.
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="ReminderId">The reminder identifier to delete.</param>
public sealed record DeleteReminderCommand(Guid VehicleId, Guid ReminderId) : ICommand;

internal sealed class DeleteReminderValidator : AbstractValidator<DeleteReminderCommand>
{
    public DeleteReminderValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.ReminderId).NotEmpty();
    }
}

internal sealed class DeleteReminderCommandHandler(
    IVehicleAccessService vehicleAccessService,
    IReminderRepository reminderRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteReminderCommand>
{
    public async Task<Result> HandleAsync(
        DeleteReminderCommand command,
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

        MaintenanceReminder? reminder = await reminderRepository.GetByIdAsync(
            command.VehicleId,
            command.ReminderId,
            cancellationToken);

        if (reminder is null)
        {
            return Result.Failure(ReminderErrors.NotFound(command.ReminderId));
        }

        reminderRepository.Remove(reminder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// Query to list maintenance reminders for a vehicle ordered by urgency (<c>Overdue</c>, <c>DueSoon</c>, <c>Upcoming</c>, <c>Completed</c>).
/// </summary>
/// <param name="VehicleId">The owning vehicle identifier.</param>
/// <param name="IncludeCompleted">Whether fulfilled reminders should be included.</param>
/// <param name="Status">Optional filter by evaluated <see cref="ReminderStatus"/>.</param>
public sealed record GetRemindersQuery(
    Guid VehicleId,
    bool IncludeCompleted = false,
    string? Status = null) : IQuery<IReadOnlyList<ReminderResponse>>;

internal sealed class GetRemindersValidator : AbstractValidator<GetRemindersQuery>
{
    public GetRemindersValidator()
    {
        RuleFor(x => x.VehicleId).NotEmpty();
        RuleFor(x => x.Status)
            .Must(raw => string.IsNullOrWhiteSpace(raw)
                         || (Enum.TryParse<ReminderStatus>(raw, ignoreCase: true, out ReminderStatus s) && Enum.IsDefined(s)))
            .WithMessage("Status filter must be one of: Upcoming, DueSoon, Overdue, Completed.");
    }
}

internal sealed class GetRemindersQueryHandler(
    IVehicleAccessService vehicleAccessService,
    IReminderRepository reminderRepository,
    TimeProvider timeProvider) : IQueryHandler<GetRemindersQuery, IReadOnlyList<ReminderResponse>>
{
    public async Task<Result<IReadOnlyList<ReminderResponse>>> HandleAsync(
        GetRemindersQuery query,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            query.VehicleId,
            VehicleAccessLevel.Read,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ReminderResponse>>(vehicleResult.Error);
        }

        Vehicle vehicle = vehicleResult.Value;
        ReminderStatus? statusFilter = string.IsNullOrWhiteSpace(query.Status)
            ? null
            : Enum.Parse<ReminderStatus>(query.Status, ignoreCase: true);

        bool loadCompleted = query.IncludeCompleted || statusFilter == ReminderStatus.Completed;
        List<MaintenanceReminder> reminders = await reminderRepository.GetListForVehicleAsync(
            vehicle.Id,
            loadCompleted,
            cancellationToken);

        DateOnly todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        IEnumerable<ReminderResponse> evaluated = reminders
            .Select(r => ReminderResponse.FromDomain(r, vehicle.CurrentOdometer, todayUtc));

        if (statusFilter.HasValue)
        {
            string targetStatus = statusFilter.Value.ToString();
            evaluated = evaluated.Where(r => string.Equals(r.Status, targetStatus, StringComparison.Ordinal));
        }

        List<ReminderResponse> sorted = evaluated
            .OrderBy(r => GetUrgencyOrder(r.Status))
            .ThenBy(r => r.RemainingDays ?? int.MaxValue)
            .ThenBy(r => r.RemainingKilometers ?? int.MaxValue)
            .ToList();

        return Result.Success<IReadOnlyList<ReminderResponse>>(sorted);
    }

    private static int GetUrgencyOrder(string status) =>
        status switch
        {
            nameof(ReminderStatus.Overdue) => 0,
            nameof(ReminderStatus.DueSoon) => 1,
            nameof(ReminderStatus.Upcoming) => 2,
            _ => 3
        };
}
