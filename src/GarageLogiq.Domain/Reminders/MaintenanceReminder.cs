using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Domain.Reminders;

/// <summary>
/// Domain entity representing a one-time or recurring service interval reminder for a <see cref="Vehicle"/>,
/// supporting mileage triggers, calendar date triggers, or whichever occurs first.
/// </summary>
public sealed class MaintenanceReminder : Entity<Guid>, IAuditableEntity
{
    private MaintenanceReminder()
    {
    }

    private MaintenanceReminder(
        Guid id,
        Guid vehicleId,
        string title,
        MaintenanceCategory category,
        Odometer? dueAtOdometer,
        DateOnly? dueOnDate,
        int? intervalKilometers,
        int? intervalMonths,
        string? notes)
        : base(id)
    {
        VehicleId = vehicleId;
        Title = title;
        Category = category;
        DueAtOdometer = dueAtOdometer;
        DueOnDate = dueOnDate;
        IntervalKilometers = intervalKilometers;
        IntervalMonths = intervalMonths;
        Notes = notes;
        IsCompleted = false;
    }

    /// <summary>Gets the identifier of the owning vehicle.</summary>
    public Guid VehicleId { get; private set; }

    /// <summary>Gets the short description of the scheduled service (e.g. <c>Výměna motorového oleje</c>).</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Gets the maintenance category associated with this reminder.</summary>
    public MaintenanceCategory Category { get; private set; }

    /// <summary>Gets the optional target odometer reading at which the service becomes due.</summary>
    public Odometer? DueAtOdometer { get; private set; }

    /// <summary>Gets the optional target calendar date on which the service becomes due.</summary>
    public DateOnly? DueOnDate { get; private set; }

    /// <summary>Gets the optional recurring mileage interval in kilometers used to schedule the next cycle.</summary>
    public int? IntervalKilometers { get; private set; }

    /// <summary>Gets the optional recurring calendar interval in months used to schedule the next cycle.</summary>
    public int? IntervalMonths { get; private set; }

    /// <summary>Gets optional notes for the upcoming service.</summary>
    public string? Notes { get; private set; }

    /// <summary>Gets a value indicating whether this reminder has been fulfilled.</summary>
    public bool IsCompleted { get; private set; }

    /// <summary>Gets the UTC timestamp when this reminder was completed, if fulfilled.</summary>
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    /// <summary>Gets the vehicle odometer reading when this reminder was completed, if fulfilled.</summary>
    public Odometer? CompletedAtOdometer { get; private set; }

    /// <summary>Gets a value indicating whether completing this reminder automatically schedules a successor reminder.</summary>
    public bool IsRecurring => IntervalKilometers.HasValue || IntervalMonths.HasValue;

    /// <inheritdoc />
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    /// <summary>
    /// Validates and creates a new <see cref="MaintenanceReminder"/> on an active <see cref="Vehicle"/>.
    /// When recurrence intervals are provided without explicit initial due targets, targets are derived from
    /// the vehicle's current odometer and <paramref name="todayUtc"/>.
    /// </summary>
    /// <param name="vehicle">The target vehicle aggregate.</param>
    /// <param name="title">The reminder title.</param>
    /// <param name="category">The maintenance category.</param>
    /// <param name="dueAtOdometer">Optional explicit target odometer.</param>
    /// <param name="dueOnDate">Optional explicit target calendar date.</param>
    /// <param name="intervalKilometers">Optional recurring kilometer interval.</param>
    /// <param name="intervalMonths">Optional recurring month interval.</param>
    /// <param name="notes">Optional notes.</param>
    /// <param name="todayUtc">The current UTC calendar date.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the created <see cref="MaintenanceReminder"/> or an error.</returns>
    public static Result<MaintenanceReminder> Create(
        Vehicle vehicle,
        string? title,
        MaintenanceCategory category,
        Odometer? dueAtOdometer,
        DateOnly? dueOnDate,
        int? intervalKilometers,
        int? intervalMonths,
        string? notes,
        DateOnly todayUtc)
    {
        ArgumentNullException.ThrowIfNull(vehicle);

        Result<(Odometer? EffectiveOdometer, DateOnly? EffectiveDate)> validated = ValidateAndResolveTargets(
            vehicle,
            title,
            category,
            dueAtOdometer,
            dueOnDate,
            intervalKilometers,
            intervalMonths,
            notes,
            todayUtc);

        if (validated.IsFailure)
        {
            return Result.Failure<MaintenanceReminder>(validated.Error);
        }

        return Result.Success(new MaintenanceReminder(
            Guid.CreateVersion7(),
            vehicle.Id,
            title!.Trim(),
            category,
            validated.Value.EffectiveOdometer,
            validated.Value.EffectiveDate,
            intervalKilometers,
            intervalMonths,
            NormalizeOptional(notes)));
    }

    /// <summary>
    /// Updates an active (uncompleted) <see cref="MaintenanceReminder"/>.
    /// </summary>
    /// <param name="vehicle">The owning vehicle aggregate.</param>
    /// <param name="title">The updated title.</param>
    /// <param name="category">The updated maintenance category.</param>
    /// <param name="dueAtOdometer">Updated optional target odometer.</param>
    /// <param name="dueOnDate">Updated optional target calendar date.</param>
    /// <param name="intervalKilometers">Updated optional recurring kilometer interval.</param>
    /// <param name="intervalMonths">Updated optional recurring month interval.</param>
    /// <param name="notes">Updated optional notes.</param>
    /// <param name="todayUtc">The current UTC calendar date.</param>
    /// <returns>A <see cref="Result"/> indicating success or a domain violation.</returns>
    public Result Update(
        Vehicle vehicle,
        string? title,
        MaintenanceCategory category,
        Odometer? dueAtOdometer,
        DateOnly? dueOnDate,
        int? intervalKilometers,
        int? intervalMonths,
        string? notes,
        DateOnly todayUtc)
    {
        ArgumentNullException.ThrowIfNull(vehicle);

        if (IsCompleted)
        {
            return Result.Failure(ReminderErrors.AlreadyCompleted);
        }

        Result<(Odometer? EffectiveOdometer, DateOnly? EffectiveDate)> validated = ValidateAndResolveTargets(
            vehicle,
            title,
            category,
            dueAtOdometer,
            dueOnDate,
            intervalKilometers,
            intervalMonths,
            notes,
            todayUtc);

        if (validated.IsFailure)
        {
            return Result.Failure(validated.Error);
        }

        Title = title!.Trim();
        Category = category;
        DueAtOdometer = validated.Value.EffectiveOdometer;
        DueOnDate = validated.Value.EffectiveDate;
        IntervalKilometers = intervalKilometers;
        IntervalMonths = intervalMonths;
        Notes = NormalizeOptional(notes);

        return Result.Success();
    }

    /// <summary>
    /// Evaluates the current <see cref="ReminderStatus"/> against the vehicle's current odometer and calendar date.
    /// </summary>
    /// <param name="currentOdometer">The vehicle's current odometer reading.</param>
    /// <param name="todayUtc">The current UTC calendar date.</param>
    /// <param name="warningKilometers">Distance threshold before <see cref="DueAtOdometer"/> considered <see cref="ReminderStatus.DueSoon"/>.</param>
    /// <param name="warningDays">Day threshold before <see cref="DueOnDate"/> considered <see cref="ReminderStatus.DueSoon"/>.</param>
    /// <returns>The evaluated <see cref="ReminderStatus"/>.</returns>
    public ReminderStatus EvaluateStatus(
        Odometer currentOdometer,
        DateOnly todayUtc,
        int warningKilometers = ReminderErrors.DefaultWarningKilometers,
        int warningDays = ReminderErrors.DefaultWarningDays)
    {
        if (IsCompleted)
        {
            return ReminderStatus.Completed;
        }

        bool isMileageOverdue = DueAtOdometer.HasValue && currentOdometer >= DueAtOdometer.Value;
        bool isDateOverdue = DueOnDate.HasValue && todayUtc > DueOnDate.Value;
        if (isMileageOverdue || isDateOverdue)
        {
            return ReminderStatus.Overdue;
        }

        bool isMileageDueSoon = DueAtOdometer.HasValue
                                && (DueAtOdometer.Value.Kilometers - currentOdometer.Kilometers) <= warningKilometers;
        bool isDateDueSoon = DueOnDate.HasValue
                             && (DueOnDate.Value.DayNumber - todayUtc.DayNumber) <= warningDays;

        return isMileageDueSoon || isDateDueSoon
            ? ReminderStatus.DueSoon
            : ReminderStatus.Upcoming;
    }

    /// <summary>
    /// Marks this reminder as completed and, when <see cref="IsRecurring"/> is <see langword="true"/>,
    /// produces the next active cycle <see cref="MaintenanceReminder"/> anchored at <paramref name="performedAtOdometer"/>
    /// and <paramref name="performedOnDate"/>.
    /// </summary>
    /// <param name="performedOnDate">The date the fulfilling maintenance occurred.</param>
    /// <param name="performedAtOdometer">The odometer reading when the fulfilling maintenance occurred.</param>
    /// <param name="completedAtUtc">The UTC timestamp of completion.</param>
    /// <returns>
    /// A <see cref="Result{TValue}"/> carrying the newly scheduled recurring <see cref="MaintenanceReminder"/>,
    /// or <see langword="null"/> when the reminder was non-recurring.
    /// </returns>
    public Result<MaintenanceReminder?> Complete(
        DateOnly performedOnDate,
        Odometer performedAtOdometer,
        DateTimeOffset completedAtUtc)
    {
        if (IsCompleted)
        {
            return Result.Failure<MaintenanceReminder?>(ReminderErrors.AlreadyCompleted);
        }

        IsCompleted = true;
        CompletedAtUtc = completedAtUtc;
        CompletedAtOdometer = performedAtOdometer;

        if (!IsRecurring)
        {
            return Result.Success<MaintenanceReminder?>(null);
        }

        Odometer? nextOdometer = null;
        if (IntervalKilometers.HasValue)
        {
            long nextKm = (long)performedAtOdometer.Kilometers + IntervalKilometers.Value;
            int cappedKm = (int)Math.Min(nextKm, VehicleErrors.MaxOdometerKm);
            nextOdometer = Odometer.Create(cappedKm).Value;
        }

        DateOnly? nextDate = IntervalMonths.HasValue
            ? performedOnDate.AddMonths(IntervalMonths.Value)
            : null;

        var nextReminder = new MaintenanceReminder(
            Guid.CreateVersion7(),
            VehicleId,
            Title,
            Category,
            nextOdometer,
            nextDate,
            IntervalKilometers,
            IntervalMonths,
            Notes);

        return Result.Success<MaintenanceReminder?>(nextReminder);
    }

    void IAuditableEntity.SetCreated(DateTimeOffset createdAtUtc) => CreatedAtUtc = createdAtUtc;

    void IAuditableEntity.SetUpdated(DateTimeOffset updatedAtUtc) => UpdatedAtUtc = updatedAtUtc;

    private static Result<(Odometer? EffectiveOdometer, DateOnly? EffectiveDate)> ValidateAndResolveTargets(
        Vehicle vehicle,
        string? title,
        MaintenanceCategory category,
        Odometer? dueAtOdometer,
        DateOnly? dueOnDate,
        int? intervalKilometers,
        int? intervalMonths,
        string? notes,
        DateOnly todayUtc)
    {
        if (vehicle.IsArchived)
        {
            return Result.Failure<(Odometer?, DateOnly?)>(VehicleErrors.Archived);
        }

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > ReminderErrors.MaxTitleLength)
        {
            return Result.Failure<(Odometer?, DateOnly?)>(ReminderErrors.InvalidTitle);
        }

        if (!Enum.IsDefined(category))
        {
            return Result.Failure<(Odometer?, DateOnly?)>(ReminderErrors.InvalidCategory);
        }

        if (intervalKilometers is <= 0 or > ReminderErrors.MaxIntervalKilometers ||
            intervalMonths is <= 0 or > ReminderErrors.MaxIntervalMonths)
        {
            return Result.Failure<(Odometer?, DateOnly?)>(ReminderErrors.InvalidRecurrenceInterval);
        }

        if (notes is not null && notes.Trim().Length > ReminderErrors.MaxNotesLength)
        {
            return Result.Failure<(Odometer?, DateOnly?)>(ReminderErrors.NotesTooLong);
        }

        Odometer? effectiveOdometer = dueAtOdometer;
        if (!effectiveOdometer.HasValue && intervalKilometers.HasValue)
        {
            long computedKm = (long)vehicle.CurrentOdometer.Kilometers + intervalKilometers.Value;
            int cappedKm = (int)Math.Min(computedKm, VehicleErrors.MaxOdometerKm);
            effectiveOdometer = Odometer.Create(cappedKm).Value;
        }

        DateOnly? effectiveDate = dueOnDate;
        if (!effectiveDate.HasValue && intervalMonths.HasValue)
        {
            effectiveDate = todayUtc.AddMonths(intervalMonths.Value);
        }

        if (!effectiveOdometer.HasValue && !effectiveDate.HasValue)
        {
            return Result.Failure<(Odometer?, DateOnly?)>(ReminderErrors.MissingDueTrigger);
        }

        return Result.Success((effectiveOdometer, effectiveDate));
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
