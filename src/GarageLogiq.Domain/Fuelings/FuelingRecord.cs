using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Domain.Fuelings;

/// <summary>
/// Domain entity representing a single fueling or EV charging event on a <see cref="Vehicle"/>,
/// supporting multi-currency cost tracking and full-to-full real consumption calculation.
/// </summary>
public sealed class FuelingRecord : Entity<Guid>, IAuditableEntity
{
    private FuelingRecord()
    {
    }

    private FuelingRecord(
        Guid id,
        Guid vehicleId,
        DateTimeOffset fueledAtUtc,
        Odometer odometer,
        FuelType fuelType,
        FuelUnit unit,
        decimal quantity,
        decimal unitPrice,
        CostEntry cost,
        bool isFullTank,
        bool missedPreviousFueling,
        string? stationName,
        string? notes)
        : base(id)
    {
        VehicleId = vehicleId;
        FueledAtUtc = fueledAtUtc;
        Odometer = odometer;
        FuelType = fuelType;
        Unit = unit;
        Quantity = quantity;
        UnitPrice = unitPrice;
        Cost = cost;
        IsFullTank = isFullTank;
        MissedPreviousFueling = missedPreviousFueling;
        StationName = stationName;
        Notes = notes;
    }

    /// <summary>Gets the owning vehicle identifier.</summary>
    public Guid VehicleId { get; private set; }

    /// <summary>Gets the UTC timestamp when the fueling or charging took place.</summary>
    public DateTimeOffset FueledAtUtc { get; private set; }

    /// <summary>Gets the vehicle odometer reading at the moment of fueling.</summary>
    public Odometer Odometer { get; private set; }

    /// <summary>Gets the fuel or energy type dispensed.</summary>
    public FuelType FuelType { get; private set; }

    /// <summary>Gets the canonical physical unit (<c>Liters</c>, <c>Kilograms</c>, or <c>KilowattHours</c>).</summary>
    public FuelUnit Unit { get; private set; }

    /// <summary>Gets the dispensed fuel/energy quantity rounded to 3 decimal places.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>Gets the price per unit in <c>Cost.OriginalCurrency</c> rounded to 3 decimal places.</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>Gets the original and base-currency cost breakdown.</summary>
    public CostEntry Cost { get; private set; } = null!;

    /// <summary>Gets a value indicating whether the tank/battery was filled to full capacity (100% baseline).</summary>
    public bool IsFullTank { get; private set; }

    /// <summary>Gets a value indicating whether one or more preceding fuelings were omitted prior to this entry.</summary>
    public bool MissedPreviousFueling { get; private set; }

    /// <summary>Gets the computed consumption per 100 km (in <see cref="Unit"/>/100 km) for full-tank segments, if available.</summary>
    public decimal? ConsumptionPer100Km { get; private set; }

    /// <summary>Gets the optional filling/charging station name.</summary>
    public string? StationName { get; private set; }

    /// <summary>Gets optional notes attached to this fueling record.</summary>
    public string? Notes { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    /// <summary>
    /// Validates all domain rules and creates a new <see cref="FuelingRecord"/> for the specified <paramref name="vehicle"/>.
    /// </summary>
    /// <param name="vehicle">The target vehicle aggregate.</param>
    /// <param name="fueledAtUtc">The UTC timestamp when fueling occurred.</param>
    /// <param name="odometer">The odometer reading at fueling.</param>
    /// <param name="fuelType">The fuel/energy type dispensed.</param>
    /// <param name="quantity">The quantity dispensed.</param>
    /// <param name="cost">The validated cost entry.</param>
    /// <param name="isFullTank">Whether the tank was filled completely.</param>
    /// <param name="missedPreviousFueling">Whether a previous fueling was missed before this entry.</param>
    /// <param name="stationName">Optional station name.</param>
    /// <param name="notes">Optional notes.</param>
    /// <param name="nowUtc">The current UTC timestamp used to guard against future dates.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the created <see cref="FuelingRecord"/> or an error.</returns>
    public static Result<FuelingRecord> Create(
        Vehicle vehicle,
        DateTimeOffset fueledAtUtc,
        Odometer odometer,
        FuelType fuelType,
        decimal quantity,
        CostEntry cost,
        bool isFullTank,
        bool missedPreviousFueling,
        string? stationName,
        string? notes,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(cost);

        Result check = ValidateCommon(vehicle, fueledAtUtc, fuelType, quantity, stationName, notes, nowUtc);
        if (check.IsFailure)
        {
            return Result.Failure<FuelingRecord>(check.Error);
        }

        decimal roundedQty = Math.Round(quantity, 3, MidpointRounding.AwayFromZero);
        decimal unitPrice = Math.Round(cost.OriginalAmount / roundedQty, 3, MidpointRounding.AwayFromZero);

        var record = new FuelingRecord(
            Guid.CreateVersion7(),
            vehicle.Id,
            fueledAtUtc.ToUniversalTime(),
            odometer,
            fuelType,
            fuelType.GetCanonicalUnit(),
            roundedQty,
            unitPrice,
            cost,
            isFullTank,
            missedPreviousFueling,
            NormalizeOptional(stationName),
            NormalizeOptional(notes));

        return Result.Success(record);
    }

    /// <summary>
    /// Updates an existing <see cref="FuelingRecord"/> after validating vehicle compatibility and field constraints.
    /// </summary>
    /// <param name="vehicle">The owning vehicle aggregate.</param>
    /// <param name="fueledAtUtc">The updated UTC timestamp.</param>
    /// <param name="odometer">The updated odometer reading.</param>
    /// <param name="fuelType">The updated fuel type.</param>
    /// <param name="quantity">The updated quantity.</param>
    /// <param name="cost">The updated cost entry.</param>
    /// <param name="isFullTank">The updated full-tank flag.</param>
    /// <param name="missedPreviousFueling">The updated missed-previous flag.</param>
    /// <param name="stationName">Updated optional station name.</param>
    /// <param name="notes">Updated optional notes.</param>
    /// <param name="nowUtc">The current UTC timestamp.</param>
    /// <returns>A <see cref="Result"/> indicating success or a domain violation.</returns>
    public Result Update(
        Vehicle vehicle,
        DateTimeOffset fueledAtUtc,
        Odometer odometer,
        FuelType fuelType,
        decimal quantity,
        CostEntry cost,
        bool isFullTank,
        bool missedPreviousFueling,
        string? stationName,
        string? notes,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(cost);

        Result check = ValidateCommon(vehicle, fueledAtUtc, fuelType, quantity, stationName, notes, nowUtc);
        if (check.IsFailure)
        {
            return check;
        }

        decimal roundedQty = Math.Round(quantity, 3, MidpointRounding.AwayFromZero);

        FueledAtUtc = fueledAtUtc.ToUniversalTime();
        Odometer = odometer;
        FuelType = fuelType;
        Unit = fuelType.GetCanonicalUnit();
        Quantity = roundedQty;
        UnitPrice = Math.Round(cost.OriginalAmount / roundedQty, 3, MidpointRounding.AwayFromZero);
        Cost = cost;
        IsFullTank = isFullTank;
        MissedPreviousFueling = missedPreviousFueling;
        StationName = NormalizeOptional(stationName);
        Notes = NormalizeOptional(notes);

        return Result.Success();
    }

    /// <summary>
    /// Updates the computed segment consumption produced by <see cref="FuelConsumptionCalculator"/>.
    /// </summary>
    /// <param name="consumptionPer100Km">The calculated consumption per 100 km, or <see langword="null"/> when not applicable.</param>
    public void SetCalculatedConsumption(decimal? consumptionPer100Km) =>
        ConsumptionPer100Km = consumptionPer100Km;

    void IAuditableEntity.SetCreated(DateTimeOffset createdAtUtc) => CreatedAtUtc = createdAtUtc;

    void IAuditableEntity.SetUpdated(DateTimeOffset updatedAtUtc) => UpdatedAtUtc = updatedAtUtc;

    private static Result ValidateCommon(
        Vehicle vehicle,
        DateTimeOffset fueledAtUtc,
        FuelType fuelType,
        decimal quantity,
        string? stationName,
        string? notes,
        DateTimeOffset nowUtc)
    {
        if (vehicle.IsArchived)
        {
            return Result.Failure(VehicleErrors.Archived);
        }

        if (!Enum.IsDefined(fuelType) || !vehicle.SupportsFuelType(fuelType))
        {
            return Result.Failure(FuelingErrors.UnsupportedFuelType(
                fuelType,
                vehicle.PrimaryFuelType,
                vehicle.SecondaryFuelType));
        }

        if (quantity is <= 0m or > FuelingErrors.MaxQuantity)
        {
            return Result.Failure(FuelingErrors.InvalidQuantity);
        }

        // Allow up to 15 minutes of client clock skew
        if (fueledAtUtc > nowUtc.AddMinutes(15))
        {
            return Result.Failure(FuelingErrors.FutureTimestamp);
        }

        if (stationName is not null && stationName.Trim().Length > FuelingErrors.MaxStationNameLength)
        {
            return Result.Failure(FuelingErrors.StationNameTooLong);
        }

        if (notes is not null && notes.Trim().Length > FuelingErrors.MaxNotesLength)
        {
            return Result.Failure(FuelingErrors.NotesTooLong);
        }

        return Result.Success();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
