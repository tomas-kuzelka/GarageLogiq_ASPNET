using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;

namespace GarageLogiq.Domain.Maintenance;

/// <summary>
/// Input specification for creating or replacing a line item (part or labor) on a <see cref="MaintenanceRecord"/>.
/// </summary>
/// <param name="Name">The part or labor description.</param>
/// <param name="OriginalAmount">The item cost in the parent record's original currency.</param>
/// <param name="PartNumber">Optional OEM or aftermarket part code.</param>
public sealed record MaintenanceItemDraft(
    string Name,
    decimal OriginalAmount,
    string? PartNumber = null);

/// <summary>
/// Child entity representing an individual spare part, fluid, or labor line item within a <see cref="MaintenanceRecord"/>.
/// </summary>
public sealed class MaintenanceItem : Entity<Guid>
{
    private MaintenanceItem()
    {
    }

    private MaintenanceItem(
        Guid id,
        Guid maintenanceRecordId,
        string name,
        decimal originalAmount,
        string? partNumber,
        int sortOrder)
        : base(id)
    {
        MaintenanceRecordId = maintenanceRecordId;
        Name = name;
        OriginalAmount = originalAmount;
        PartNumber = partNumber;
        SortOrder = sortOrder;
    }

    /// <summary>Gets the identifier of the parent <see cref="MaintenanceRecord"/>.</summary>
    public Guid MaintenanceRecordId { get; private set; }

    /// <summary>Gets the description of the spare part or labor operation.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets the item cost in the parent record's <c>OriginalCurrency</c> rounded to 2 decimal places.</summary>
    public decimal OriginalAmount { get; private set; }

    /// <summary>Gets the optional OEM or aftermarket spare-part number.</summary>
    public string? PartNumber { get; private set; }

    /// <summary>Gets the 0-based display order of the item on the maintenance record.</summary>
    public int SortOrder { get; private set; }

    /// <summary>
    /// Validates and creates a <see cref="MaintenanceItem"/> child entity.
    /// </summary>
    /// <param name="maintenanceRecordId">The parent maintenance record identifier.</param>
    /// <param name="draft">The item draft specification.</param>
    /// <param name="sortOrder">The 0-based position in the item list.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the created <see cref="MaintenanceItem"/> or a validation error.</returns>
    public static Result<MaintenanceItem> Create(
        Guid maintenanceRecordId,
        MaintenanceItemDraft draft,
        int sortOrder)
    {
        ArgumentNullException.ThrowIfNull(draft);

        if (string.IsNullOrWhiteSpace(draft.Name) || draft.Name.Trim().Length > MaintenanceErrors.MaxItemNameLength)
        {
            return Result.Failure<MaintenanceItem>(MaintenanceErrors.InvalidItemName);
        }

        if (draft.OriginalAmount is < 0m or > CostErrors.MaxAmount)
        {
            return Result.Failure<MaintenanceItem>(CostErrors.InvalidAmount);
        }

        if (draft.PartNumber is not null && draft.PartNumber.Trim().Length > MaintenanceErrors.MaxPartNumberLength)
        {
            return Result.Failure<MaintenanceItem>(MaintenanceErrors.PartNumberTooLong);
        }

        string? normalizedPartNumber = string.IsNullOrWhiteSpace(draft.PartNumber)
            ? null
            : draft.PartNumber.Trim();

        return Result.Success(new MaintenanceItem(
            Guid.CreateVersion7(),
            maintenanceRecordId,
            draft.Name.Trim(),
            Math.Round(draft.OriginalAmount, 2, MidpointRounding.AwayFromZero),
            normalizedPartNumber,
            sortOrder));
    }
}
