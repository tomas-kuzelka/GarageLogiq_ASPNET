using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Reminders;

/// <summary>
/// Evaluated urgency state of a <see cref="MaintenanceReminder"/> relative to a vehicle's current odometer and date.
/// </summary>
public enum ReminderStatus
{
    /// <summary>The reminder is active and outside the warning window.</summary>
    Upcoming = 1,

    /// <summary>The reminder is approaching its due odometer or due date within the warning threshold.</summary>
    DueSoon = 2,

    /// <summary>The reminder has exceeded either its due odometer or its due calendar date.</summary>
    Overdue = 3,

    /// <summary>The reminder has already been fulfilled.</summary>
    Completed = 4
}

/// <summary>
/// Catalog of structured domain errors for <see cref="MaintenanceReminder"/> scheduling and completion.
/// </summary>
public static class ReminderErrors
{
    /// <summary>Maximum allowed length for a reminder title.</summary>
    public const int MaxTitleLength = 150;

    /// <summary>Maximum allowed length for reminder notes.</summary>
    public const int MaxNotesLength = 1000;

    /// <summary>Default mileage warning window prior to <c>DueAtOdometer</c> (in kilometers).</summary>
    public const int DefaultWarningKilometers = 1_000;

    /// <summary>Default calendar warning window prior to <c>DueOnDate</c> (in days).</summary>
    public const int DefaultWarningDays = 30;

    /// <summary>Maximum allowed recurring kilometer interval.</summary>
    public const int MaxIntervalKilometers = 500_000;

    /// <summary>Maximum allowed recurring month interval.</summary>
    public const int MaxIntervalMonths = 240;

    /// <summary>Returned when a reminder title is empty or exceeds <see cref="MaxTitleLength"/>.</summary>
    public static readonly Error InvalidTitle = Error.Validation(
        "Reminder.InvalidTitle",
        $"Reminder title is required and cannot exceed {MaxTitleLength} characters.");

    /// <summary>Returned when the reminder category enum value is undefined.</summary>
    public static readonly Error InvalidCategory = Error.Validation(
        "Reminder.InvalidCategory",
        "A valid maintenance category is required for a reminder.");

    /// <summary>Returned when neither an odometer target/interval nor a calendar date target/interval was provided.</summary>
    public static readonly Error MissingDueTrigger = Error.Validation(
        "Reminder.MissingDueTrigger",
        "A maintenance reminder must specify at least a due odometer/kilometer interval or a due date/month interval.");

    /// <summary>Returned when recurring kilometer or month intervals are zero, negative, or out of range.</summary>
    public static readonly Error InvalidRecurrenceInterval = Error.Validation(
        "Reminder.InvalidRecurrenceInterval",
        $"IntervalKilometers must be 1..{MaxIntervalKilometers} and IntervalMonths must be 1..{MaxIntervalMonths} when specified.");

    /// <summary>Returned when notes exceed <see cref="MaxNotesLength"/>.</summary>
    public static readonly Error NotesTooLong = Error.Validation(
        "Reminder.NotesTooLong",
        $"Reminder notes cannot exceed {MaxNotesLength} characters.");

    /// <summary>Returned when attempting to modify or complete a reminder that is already completed.</summary>
    public static readonly Error AlreadyCompleted = Error.Problem(
        "Reminder.AlreadyCompleted",
        "This maintenance reminder has already been completed.");

    /// <summary>Creates a not-found error for a reminder identifier.</summary>
    /// <param name="reminderId">The reminder identifier.</param>
    /// <returns>A structured not-found <see cref="Error"/>.</returns>
    public static Error NotFound(Guid reminderId) => Error.NotFound(
        "Reminder.NotFound",
        $"Maintenance reminder with ID '{reminderId}' was not found.");
}
