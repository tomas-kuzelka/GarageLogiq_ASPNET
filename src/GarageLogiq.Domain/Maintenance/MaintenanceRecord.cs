using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Domain.Maintenance;

/// <summary>
/// Domain entity representing a service, repair, or inspection record on a <see cref="Vehicle"/>,
/// supporting multi-currency costs, optional itemized part/labor breakdowns, and reminder completion linking.
/// </summary>
public sealed class MaintenanceRecord : Entity<Guid>, IAuditableEntity
{
    private readonly List<MaintenanceItem> _items = [];

    private MaintenanceRecord()
    {
    }

    private MaintenanceRecord(
        Guid id,
        Guid vehicleId,
        Guid? completedReminderId,
        DateOnly performedOn,
        Odometer odometer,
        MaintenanceCategory category,
        string title,
        CostEntry cost,
        string? workshopName,
        string? notes,
        List<MaintenanceItem> items)
        : base(id)
    {
        VehicleId = vehicleId;
        CompletedReminderId = completedReminderId;
        PerformedOn = performedOn;
        Odometer = odometer;
        Category = category;
        Title = title;
        Cost = cost;
        WorkshopName = workshopName;
        Notes = notes;
        _items = items;
    }

    /// <summary>Gets the identifier of the owning vehicle.</summary>
    public Guid VehicleId { get; private set; }

    /// <summary>Gets the optional identifier of the maintenance reminder fulfilled by this service record.</summary>
    public Guid? CompletedReminderId { get; private set; }

    /// <summary>Gets the calendar date when the maintenance was performed.</summary>
    public DateOnly PerformedOn { get; private set; }

    /// <summary>Gets the vehicle odometer reading when the maintenance was performed.</summary>
    public Odometer Odometer { get; private set; }

    /// <summary>Gets the category of maintenance performed.</summary>
    public MaintenanceCategory Category { get; private set; }

    /// <summary>Gets the short summary title of the maintenance operation.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Gets the original and base-currency total cost breakdown.</summary>
    public CostEntry Cost { get; private set; } = null!;

    /// <summary>Gets the optional workshop or mechanic name (or DIY note).</summary>
    public string? WorkshopName { get; private set; }

    /// <summary>Gets optional detailed notes about the maintenance work.</summary>
    public string? Notes { get; private set; }

    /// <summary>Gets the ordered read-only collection of itemized parts and labor entries.</summary>
    public IReadOnlyList<MaintenanceItem> Items => _items.AsReadOnly();

    /// <inheritdoc />
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    /// <summary>
    /// Validates all domain invariants (including itemized vs. lump-sum totals and multi-currency conversion)
    /// and creates a new <see cref="MaintenanceRecord"/>.
    /// </summary>
    /// <param name="vehicle">The target vehicle aggregate.</param>
    /// <param name="performedOn">The calendar date when the work was performed.</param>
    /// <param name="odometer">The odometer reading at service.</param>
    /// <param name="category">The maintenance category.</param>
    /// <param name="title">The short title of the work.</param>
    /// <param name="originalAmount">Optional lump-sum total; required when <paramref name="itemDrafts"/> is empty.</param>
    /// <param name="originalCurrencyCode">Optional ISO 4217 currency code; defaults to vehicle base currency.</param>
    /// <param name="baseAmount">Optional settled amount in the vehicle's base currency (required for foreign currencies).</param>
    /// <param name="workshopName">Optional workshop name.</param>
    /// <param name="notes">Optional detailed notes.</param>
    /// <param name="itemDrafts">Optional list of itemized parts and labor entries.</param>
    /// <param name="completedReminderId">Optional linked reminder identifier.</param>
    /// <param name="todayUtc">The current UTC calendar date used to guard against future dates.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the created <see cref="MaintenanceRecord"/> or an error.</returns>
    public static Result<MaintenanceRecord> Create(
        Vehicle vehicle,
        DateOnly performedOn,
        Odometer odometer,
        MaintenanceCategory category,
        string? title,
        decimal? originalAmount,
        string? originalCurrencyCode,
        decimal? baseAmount,
        string? workshopName,
        string? notes,
        IReadOnlyList<MaintenanceItemDraft>? itemDrafts,
        Guid? completedReminderId,
        DateOnly todayUtc)
    {
        ArgumentNullException.ThrowIfNull(vehicle);

        var recordId = Guid.CreateVersion7();

        Result<(CostEntry Cost, List<MaintenanceItem> Items)> validated = ValidateAndBuildCostAndItems(
            recordId,
            vehicle,
            performedOn,
            category,
            title,
            originalAmount,
            originalCurrencyCode,
            baseAmount,
            workshopName,
            notes,
            itemDrafts,
            todayUtc);

        if (validated.IsFailure)
        {
            return Result.Failure<MaintenanceRecord>(validated.Error);
        }

        return Result.Success(new MaintenanceRecord(
            recordId,
            vehicle.Id,
            completedReminderId,
            performedOn,
            odometer,
            category,
            title!.Trim(),
            validated.Value.Cost,
            NormalizeOptional(workshopName),
            NormalizeOptional(notes),
            validated.Value.Items));
    }

    /// <summary>
    /// Updates the maintenance record and replaces its itemized line items atomically.
    /// </summary>
    /// <param name="vehicle">The owning vehicle aggregate.</param>
    /// <param name="performedOn">The updated calendar date.</param>
    /// <param name="odometer">The updated odometer reading.</param>
    /// <param name="category">The updated maintenance category.</param>
    /// <param name="title">The updated title.</param>
    /// <param name="originalAmount">Optional updated lump-sum total.</param>
    /// <param name="originalCurrencyCode">Optional updated currency code.</param>
    /// <param name="baseAmount">Optional updated base-currency amount.</param>
    /// <param name="workshopName">Updated optional workshop name.</param>
    /// <param name="notes">Updated optional notes.</param>
    /// <param name="itemDrafts">Updated optional list of line items.</param>
    /// <param name="todayUtc">The current UTC calendar date.</param>
    /// <returns>A <see cref="Result"/> indicating success or a domain violation.</returns>
    public Result Update(
        Vehicle vehicle,
        DateOnly performedOn,
        Odometer odometer,
        MaintenanceCategory category,
        string? title,
        decimal? originalAmount,
        string? originalCurrencyCode,
        decimal? baseAmount,
        string? workshopName,
        string? notes,
        IReadOnlyList<MaintenanceItemDraft>? itemDrafts,
        DateOnly todayUtc)
    {
        ArgumentNullException.ThrowIfNull(vehicle);

        Result<(CostEntry Cost, List<MaintenanceItem> Items)> validated = ValidateAndBuildCostAndItems(
            Id,
            vehicle,
            performedOn,
            category,
            title,
            originalAmount,
            originalCurrencyCode,
            baseAmount,
            workshopName,
            notes,
            itemDrafts,
            todayUtc);

        if (validated.IsFailure)
        {
            return Result.Failure(validated.Error);
        }

        PerformedOn = performedOn;
        Odometer = odometer;
        Category = category;
        Title = title!.Trim();
        Cost = validated.Value.Cost;
        WorkshopName = NormalizeOptional(workshopName);
        Notes = NormalizeOptional(notes);

        _items.Clear();
        _items.AddRange(validated.Value.Items);

        return Result.Success();
    }

    void IAuditableEntity.SetCreated(DateTimeOffset createdAtUtc) => CreatedAtUtc = createdAtUtc;

    void IAuditableEntity.SetUpdated(DateTimeOffset updatedAtUtc) => UpdatedAtUtc = updatedAtUtc;

    private static Result<(CostEntry Cost, List<MaintenanceItem> Items)> ValidateAndBuildCostAndItems(
        Guid recordId,
        Vehicle vehicle,
        DateOnly performedOn,
        MaintenanceCategory category,
        string? title,
        decimal? originalAmount,
        string? originalCurrencyCode,
        decimal? baseAmount,
        string? workshopName,
        string? notes,
        IReadOnlyList<MaintenanceItemDraft>? itemDrafts,
        DateOnly todayUtc)
    {
        if (vehicle.IsArchived)
        {
            return Result.Failure<(CostEntry, List<MaintenanceItem>)>(VehicleErrors.Archived);
        }

        if (!Enum.IsDefined(category))
        {
            return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.InvalidCategory);
        }

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaintenanceErrors.MaxTitleLength)
        {
            return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.InvalidTitle);
        }

        // Allow +1 day tolerance for western/eastern timezone differences relative to UTC date
        if (performedOn > todayUtc.AddDays(1))
        {
            return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.FutureDate);
        }

        if (workshopName is not null && workshopName.Trim().Length > MaintenanceErrors.MaxWorkshopNameLength)
        {
            return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.WorkshopNameTooLong);
        }

        if (notes is not null && notes.Trim().Length > MaintenanceErrors.MaxNotesLength)
        {
            return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.NotesTooLong);
        }

        var builtItems = new List<MaintenanceItem>();
        if (itemDrafts is { Count: > 0 })
        {
            if (itemDrafts.Count > MaintenanceErrors.MaxItemsPerRecord)
            {
                return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.TooManyItems);
            }

            for (int i = 0; i < itemDrafts.Count; i++)
            {
                Result<MaintenanceItem> itemResult = MaintenanceItem.Create(recordId, itemDrafts[i], i);
                if (itemResult.IsFailure)
                {
                    return Result.Failure<(CostEntry, List<MaintenanceItem>)>(itemResult.Error);
                }

                builtItems.Add(itemResult.Value);
            }
        }

        decimal effectiveOriginalAmount;
        if (builtItems.Count > 0)
        {
            decimal itemsSum = builtItems.Sum(i => i.OriginalAmount);
            if (originalAmount.HasValue &&
                Math.Round(originalAmount.Value, 2, MidpointRounding.AwayFromZero) != itemsSum)
            {
                return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.TotalDoesNotMatchItemsSum);
            }

            effectiveOriginalAmount = itemsSum;
        }
        else
        {
            if (!originalAmount.HasValue)
            {
                return Result.Failure<(CostEntry, List<MaintenanceItem>)>(MaintenanceErrors.MissingTotalAmount);
            }

            effectiveOriginalAmount = originalAmount.Value;
        }

        Result<CostEntry> costResult = CostEntry.Create(
            effectiveOriginalAmount,
            originalCurrencyCode,
            baseAmount,
            vehicle.BaseCurrency);

        return costResult.IsFailure
            ? Result.Failure<(CostEntry, List<MaintenanceItem>)>(costResult.Error)
            : Result.Success((costResult.Value, builtItems));
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
