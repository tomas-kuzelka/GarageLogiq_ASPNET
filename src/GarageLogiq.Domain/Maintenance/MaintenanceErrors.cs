using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Maintenance;

/// <summary>
/// Domain event raised when a maintenance record is permanently deleted so dependent infrastructure
/// (such as physical PDF invoice attachments) can clean up associated files after transaction commit.
/// </summary>
/// <param name="MaintenanceRecordId">The identifier of the deleted maintenance record.</param>
/// <param name="VehicleId">The identifier of the owning vehicle.</param>
/// <param name="OccurredOnUtc">The UTC timestamp when deletion occurred.</param>
public sealed record MaintenanceRecordDeletedDomainEvent(
    Guid MaintenanceRecordId,
    Guid VehicleId,
    DateTimeOffset OccurredOnUtc) : DomainEventBase(OccurredOnUtc);

/// <summary>
/// Catalog of structured domain errors for maintenance records and line items.
/// </summary>
public static class MaintenanceErrors
{
    /// <summary>Maximum allowed length for a maintenance record title.</summary>
    public const int MaxTitleLength = 150;

    /// <summary>Maximum allowed length for a workshop / service provider name.</summary>
    public const int MaxWorkshopNameLength = 120;

    /// <summary>Maximum allowed length for maintenance notes.</summary>
    public const int MaxNotesLength = 2000;

    /// <summary>Maximum allowed length for an individual line-item name.</summary>
    public const int MaxItemNameLength = 150;

    /// <summary>Maximum allowed length for a spare-part number / SKU.</summary>
    public const int MaxPartNumberLength = 64;

    /// <summary>Maximum number of line items permitted on a single maintenance record.</summary>
    public const int MaxItemsPerRecord = 100;

    /// <summary>Returned when a maintenance record title is empty or exceeds <see cref="MaxTitleLength"/>.</summary>
    public static readonly Error InvalidTitle = Error.Validation(
        "Maintenance.InvalidTitle",
        $"Maintenance title is required and cannot exceed {MaxTitleLength} characters.");

    /// <summary>Returned when the maintenance category enum value is undefined.</summary>
    public static readonly Error InvalidCategory = Error.Validation(
        "Maintenance.InvalidCategory",
        "A valid maintenance category is required.");

    /// <summary>Returned when the service date lies in the future.</summary>
    public static readonly Error FutureDate = Error.Validation(
        "Maintenance.FutureDate",
        "Maintenance performed date cannot be in the future.");

    /// <summary>Returned when workshop name exceeds <see cref="MaxWorkshopNameLength"/>.</summary>
    public static readonly Error WorkshopNameTooLong = Error.Validation(
        "Maintenance.WorkshopNameTooLong",
        $"Workshop name cannot exceed {MaxWorkshopNameLength} characters.");

    /// <summary>Returned when notes exceed <see cref="MaxNotesLength"/>.</summary>
    public static readonly Error NotesTooLong = Error.Validation(
        "Maintenance.NotesTooLong",
        $"Notes cannot exceed {MaxNotesLength} characters.");

    /// <summary>Returned when neither line items nor an explicit total amount were supplied.</summary>
    public static readonly Error MissingTotalAmount = Error.Validation(
        "Maintenance.MissingTotalAmount",
        "OriginalAmount is required when no line items are provided.");

    /// <summary>Returned when both OriginalAmount and line items are supplied, and OriginalAmount does not equal the sum of line items.</summary>
    public static readonly Error TotalDoesNotMatchItemsSum = Error.Validation(
        "Maintenance.TotalDoesNotMatchItemsSum",
        "When line items are provided, OriginalAmount must either be omitted or equal the exact sum of item amounts.");

    /// <summary>Returned when more than <see cref="MaxItemsPerRecord"/> line items are supplied.</summary>
    public static readonly Error TooManyItems = Error.Validation(
        "Maintenance.TooManyItems",
        $"A maintenance record cannot contain more than {MaxItemsPerRecord} line items.");

    /// <summary>Returned when a line-item name is empty or exceeds <see cref="MaxItemNameLength"/>.</summary>
    public static readonly Error InvalidItemName = Error.Validation(
        "Maintenance.InvalidItemName",
        $"Line item name is required and cannot exceed {MaxItemNameLength} characters.");

    /// <summary>Returned when a line-item part number exceeds <see cref="MaxPartNumberLength"/>.</summary>
    public static readonly Error PartNumberTooLong = Error.Validation(
        "Maintenance.PartNumberTooLong",
        $"Part number cannot exceed {MaxPartNumberLength} characters.");

    /// <summary>Creates a not-found error for a maintenance record identifier.</summary>
    /// <param name="recordId">The maintenance record identifier.</param>
    /// <returns>A structured not-found <see cref="Error"/>.</returns>
    public static Error NotFound(Guid recordId) => Error.NotFound(
        "Maintenance.NotFound",
        $"Maintenance record with ID '{recordId}' was not found.");
}
