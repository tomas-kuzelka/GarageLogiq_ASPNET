using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Attachments;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Maintenance;

namespace GarageLogiq.Domain.Vehicles;

/// <summary>
/// Aggregate root representing a motor vehicle in a user's garage, including dual-fuel powertrain support,
/// base currency for TCO accounting, odometer state, and archival lifecycle.
/// </summary>
public sealed class Vehicle : AggregateRoot<Guid>
{
    private Vehicle()
    {
    }

    private Vehicle(
        Guid id,
        Guid ownerId,
        string name,
        string make,
        string model,
        int manufactureYear,
        LicensePlate? licensePlate,
        Vin? vin,
        FuelType primaryFuelType,
        FuelType? secondaryFuelType,
        CurrencyCode baseCurrency,
        Odometer initialOdometer,
        string? notes)
        : base(id)
    {
        OwnerId = ownerId;
        Name = name;
        Make = make;
        Model = model;
        ManufactureYear = manufactureYear;
        LicensePlate = licensePlate;
        Vin = vin;
        PrimaryFuelType = primaryFuelType;
        SecondaryFuelType = secondaryFuelType;
        BaseCurrency = baseCurrency;
        InitialOdometer = initialOdometer;
        CurrentOdometer = initialOdometer;
        IsArchived = false;
        Notes = notes;
    }

    /// <summary>Gets the identifier of the user who owns this vehicle.</summary>
    public Guid OwnerId { get; private set; }

    /// <summary>Gets the user-defined display name / nickname of the vehicle.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets the vehicle manufacturer (e.g. <c>Škoda</c>, <c>Toyota</c>).</summary>
    public string Make { get; private set; } = string.Empty;

    /// <summary>Gets the vehicle model designation (e.g. <c>Octavia IV</c>).</summary>
    public string Model { get; private set; } = string.Empty;

    /// <summary>Gets the year the vehicle was manufactured.</summary>
    public int ManufactureYear { get; private set; }

    /// <summary>Gets the optional registration / license plate value object.</summary>
    public LicensePlate? LicensePlate { get; private set; }

    /// <summary>Gets the optional 17-character ISO 3779 VIN value object.</summary>
    public Vin? Vin { get; private set; }

    /// <summary>Gets the primary powertrain fuel or energy type.</summary>
    public FuelType PrimaryFuelType { get; private set; }

    /// <summary>Gets the optional secondary fuel/energy type (for LPG, CNG bi-fuel, or Plug-in Hybrids).</summary>
    public FuelType? SecondaryFuelType { get; private set; }

    /// <summary>Gets the primary ISO 4217 currency code in which total cost statistics are tracked for this vehicle.</summary>
    public CurrencyCode BaseCurrency { get; private set; } = null!;

    /// <summary>Gets the odometer reading at the time the vehicle entered the user's tracking.</summary>
    public Odometer InitialOdometer { get; private set; }

    /// <summary>Gets the highest recorded odometer reading of the vehicle.</summary>
    public Odometer CurrentOdometer { get; private set; }

    /// <summary>Gets a value indicating whether the vehicle is archived (e.g. sold or retired).</summary>
    public bool IsArchived { get; private set; }

    /// <summary>Gets optional free-form notes about the vehicle.</summary>
    public string? Notes { get; private set; }

    /// <summary>
    /// Creates a new <see cref="Vehicle"/> aggregate root after validating all domain invariants.
    /// </summary>
    /// <param name="ownerId">The owning user identifier.</param>
    /// <param name="name">The display name of the vehicle.</param>
    /// <param name="make">The vehicle manufacturer.</param>
    /// <param name="model">The vehicle model.</param>
    /// <param name="manufactureYear">The manufacture year.</param>
    /// <param name="licensePlate">Optional validated license plate.</param>
    /// <param name="vin">Optional validated 17-character VIN.</param>
    /// <param name="primaryFuelType">The primary fuel/energy type.</param>
    /// <param name="secondaryFuelType">Optional secondary fuel/energy type.</param>
    /// <param name="baseCurrency">The base accounting currency of the vehicle.</param>
    /// <param name="initialOdometer">The starting odometer reading.</param>
    /// <param name="notes">Optional vehicle notes.</param>
    /// <param name="occurredOnUtc">The UTC timestamp of creation.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the created <see cref="Vehicle"/> or a domain error.</returns>
    public static Result<Vehicle> Create(
        Guid ownerId,
        string? name,
        string? make,
        string? model,
        int manufactureYear,
        LicensePlate? licensePlate,
        Vin? vin,
        FuelType primaryFuelType,
        FuelType? secondaryFuelType,
        CurrencyCode baseCurrency,
        Odometer initialOdometer,
        string? notes,
        DateTimeOffset occurredOnUtc)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner identifier cannot be empty.", nameof(ownerId));
        }

        ArgumentNullException.ThrowIfNull(baseCurrency);

        Result metadataCheck = ValidateMetadata(
            name,
            make,
            model,
            manufactureYear,
            primaryFuelType,
            secondaryFuelType,
            notes,
            occurredOnUtc.Year);

        if (metadataCheck.IsFailure)
        {
            return Result.Failure<Vehicle>(metadataCheck.Error);
        }

        var vehicle = new Vehicle(
            Guid.CreateVersion7(),
            ownerId,
            name!.Trim(),
            make!.Trim(),
            model!.Trim(),
            manufactureYear,
            licensePlate,
            vin,
            primaryFuelType,
            secondaryFuelType,
            baseCurrency,
            initialOdometer,
            NormalizeNotes(notes));

        vehicle.RaiseDomainEvent(new VehicleCreatedDomainEvent(vehicle.Id, ownerId, occurredOnUtc));

        return Result.Success(vehicle);
    }

    /// <summary>
    /// Updates editable descriptive and powertrain attributes of an active vehicle.
    /// </summary>
    /// <param name="name">The updated display name.</param>
    /// <param name="make">The updated manufacturer.</param>
    /// <param name="model">The updated model.</param>
    /// <param name="manufactureYear">The updated manufacture year.</param>
    /// <param name="licensePlate">The updated optional license plate.</param>
    /// <param name="vin">The updated optional VIN.</param>
    /// <param name="primaryFuelType">The updated primary fuel type.</param>
    /// <param name="secondaryFuelType">The updated optional secondary fuel type.</param>
    /// <param name="initialOdometer">The updated initial odometer reading.</param>
    /// <param name="notes">The updated optional notes.</param>
    /// <param name="currentYear">The current calendar year for manufacture-year validation.</param>
    /// <returns>A <see cref="Result"/> indicating success or a domain error.</returns>
    public Result UpdateDetails(
        string? name,
        string? make,
        string? model,
        int manufactureYear,
        LicensePlate? licensePlate,
        Vin? vin,
        FuelType primaryFuelType,
        FuelType? secondaryFuelType,
        Odometer initialOdometer,
        string? notes,
        int currentYear)
    {
        if (IsArchived)
        {
            return Result.Failure(VehicleErrors.Archived);
        }

        if (initialOdometer > CurrentOdometer)
        {
            return Result.Failure(VehicleErrors.InitialOdometerExceedsCurrent);
        }

        Result metadataCheck = ValidateMetadata(
            name,
            make,
            model,
            manufactureYear,
            primaryFuelType,
            secondaryFuelType,
            notes,
            currentYear);

        if (metadataCheck.IsFailure)
        {
            return metadataCheck;
        }

        Name = name!.Trim();
        Make = make!.Trim();
        Model = model!.Trim();
        ManufactureYear = manufactureYear;
        LicensePlate = licensePlate;
        Vin = vin;
        PrimaryFuelType = primaryFuelType;
        SecondaryFuelType = secondaryFuelType;
        InitialOdometer = initialOdometer;
        Notes = NormalizeNotes(notes);

        return Result.Success();
    }

    /// <summary>
    /// Performs a standalone odometer advancement, rejecting readings below <see cref="CurrentOdometer"/>.
    /// </summary>
    /// <param name="newOdometer">The new odometer reading.</param>
    /// <returns>A <see cref="Result"/> indicating success or a domain rule violation.</returns>
    public Result UpdateOdometer(Odometer newOdometer)
    {
        if (IsArchived)
        {
            return Result.Failure(VehicleErrors.Archived);
        }

        if (newOdometer < CurrentOdometer)
        {
            return Result.Failure(VehicleErrors.OdometerCannotDecrease);
        }

        CurrentOdometer = newOdometer;
        return Result.Success();
    }

    /// <summary>
    /// Synchronizes <see cref="CurrentOdometer"/> when operational records (fueling or maintenance) push the highest reading forward.
    /// </summary>
    /// <param name="recordedOdometer">The odometer reading from a newly recorded or edited event.</param>
    public void AdvanceOdometerIfHigher(Odometer recordedOdometer)
    {
        if (recordedOdometer > CurrentOdometer)
        {
            CurrentOdometer = recordedOdometer;
        }
    }

    /// <summary>
    /// Recomputes <see cref="CurrentOdometer"/> after editing or deleting an operational record so typos can be corrected cleanly.
    /// </summary>
    /// <param name="highestOperationalOdometer">The highest odometer across all remaining fueling and maintenance records, if any.</param>
    public void SyncOdometerFromHistory(Odometer? highestOperationalOdometer)
    {
        Odometer floor = InitialOdometer;
        if (highestOperationalOdometer.HasValue && highestOperationalOdometer.Value > floor)
        {
            floor = highestOperationalOdometer.Value;
        }

        CurrentOdometer = floor;
    }

    /// <summary>
    /// Raises <see cref="FuelingRecordDeletedDomainEvent"/> on the aggregate root when a child fueling record is deleted.
    /// </summary>
    /// <param name="fuelingRecordId">The deleted fueling record identifier.</param>
    /// <param name="occurredOnUtc">The UTC timestamp of deletion.</param>
    public void NotifyFuelingRecordDeleted(Guid fuelingRecordId, DateTimeOffset occurredOnUtc) =>
        RaiseDomainEvent(new FuelingRecordDeletedDomainEvent(fuelingRecordId, Id, occurredOnUtc));

    /// <summary>
    /// Raises <see cref="MaintenanceRecordDeletedDomainEvent"/> on the aggregate root when a child maintenance record is deleted.
    /// </summary>
    /// <param name="maintenanceRecordId">The deleted maintenance record identifier.</param>
    /// <param name="occurredOnUtc">The UTC timestamp of deletion.</param>
    public void NotifyMaintenanceRecordDeleted(Guid maintenanceRecordId, DateTimeOffset occurredOnUtc) =>
        RaiseDomainEvent(new MaintenanceRecordDeletedDomainEvent(maintenanceRecordId, Id, occurredOnUtc));

    /// <summary>
    /// Raises <see cref="AttachmentDeletedDomainEvent"/> on the aggregate root when an individual attachment is deleted.
    /// </summary>
    /// <param name="attachmentId">The deleted attachment identifier.</param>
    /// <param name="storageKey">The physical storage key to clean up after commit.</param>
    /// <param name="occurredOnUtc">The UTC timestamp of deletion.</param>
    public void NotifyAttachmentDeleted(Guid attachmentId, string storageKey, DateTimeOffset occurredOnUtc) =>
        RaiseDomainEvent(new AttachmentDeletedDomainEvent(attachmentId, Id, storageKey, occurredOnUtc));

    /// <summary>
    /// Determines whether the specified <paramref name="fuelType"/> is supported by this vehicle's primary or secondary powertrain.
    /// </summary>
    /// <param name="fuelType">The fuel or energy type to check.</param>
    /// <returns><see langword="true"/> if supported; otherwise, <see langword="false"/>.</returns>
    public bool SupportsFuelType(FuelType fuelType) =>
        PrimaryFuelType == fuelType || SecondaryFuelType == fuelType;

    /// <summary>
    /// Archives or restores the vehicle while preserving all historical records.
    /// </summary>
    /// <param name="isArchived">When <see langword="true"/>, archives the vehicle; when <see langword="false"/>, restores it.</param>
    public void SetArchived(bool isArchived) => IsArchived = isArchived;

    /// <summary>
    /// Marks the vehicle for permanent deletion and raises <see cref="VehicleDeletedDomainEvent"/>.
    /// </summary>
    /// <param name="occurredOnUtc">The UTC timestamp of deletion.</param>
    public void MarkDeleted(DateTimeOffset occurredOnUtc) =>
        RaiseDomainEvent(new VehicleDeletedDomainEvent(Id, OwnerId, occurredOnUtc));

    private static Result ValidateMetadata(
        string? name,
        string? make,
        string? model,
        int manufactureYear,
        FuelType primaryFuelType,
        FuelType? secondaryFuelType,
        string? notes,
        int currentYear)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > VehicleErrors.MaxNameLength)
        {
            return Result.Failure(VehicleErrors.InvalidName);
        }

        if (string.IsNullOrWhiteSpace(make) || make.Trim().Length > VehicleErrors.MaxMakeLength)
        {
            return Result.Failure(VehicleErrors.InvalidMake);
        }

        if (string.IsNullOrWhiteSpace(model) || model.Trim().Length > VehicleErrors.MaxModelLength)
        {
            return Result.Failure(VehicleErrors.InvalidModel);
        }

        if (manufactureYear < VehicleErrors.MinManufactureYear || manufactureYear > currentYear + 1)
        {
            return Result.Failure(VehicleErrors.InvalidManufactureYear);
        }

        if (!Enum.IsDefined(primaryFuelType))
        {
            return Result.Failure(Error.Validation("Vehicle.InvalidFuelType", "Primary fuel type is invalid."));
        }

        if (secondaryFuelType.HasValue)
        {
            if (!Enum.IsDefined(secondaryFuelType.Value))
            {
                return Result.Failure(Error.Validation("Vehicle.InvalidFuelType", "Secondary fuel type is invalid."));
            }

            if (secondaryFuelType.Value == primaryFuelType)
            {
                return Result.Failure(VehicleErrors.DuplicateSecondaryFuelType);
            }
        }

        if (notes is not null && notes.Trim().Length > VehicleErrors.MaxNotesLength)
        {
            return Result.Failure(VehicleErrors.NotesTooLong);
        }

        return Result.Success();
    }

    private static string? NormalizeNotes(string? notes) =>
        string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
}
