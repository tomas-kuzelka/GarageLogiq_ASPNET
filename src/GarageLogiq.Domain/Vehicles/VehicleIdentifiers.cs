using System.Diagnostics.CodeAnalysis;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Vehicles;

/// <summary>
/// Value object representing a normalized 17-character Vehicle Identification Number (ISO 3779).
/// </summary>
public sealed record Vin
{
    private Vin(string value)
    {
        Value = value;
    }

    /// <summary>Gets the uppercase 17-character VIN string.</summary>
    public string Value { get; }

    /// <summary>Implicitly converts a <see cref="Vin"/> to its underlying string value.</summary>
    /// <param name="vin">The VIN value object.</param>
    [SuppressMessage("Usage", "CA2225:Operator overloads have named alternates", Justification = "Value and ToString() provide explicit access.")]
    public static implicit operator string(Vin vin)
    {
        ArgumentNullException.ThrowIfNull(vin);
        return vin.Value;
    }

    /// <summary>
    /// Validates and creates an optional <see cref="Vin"/> value object (returns <see langword="null"/> when input is blank).
    /// </summary>
    /// <param name="rawVin">The raw VIN string.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the normalized <see cref="Vin"/> (or <see langword="null"/>) or <see cref="VehicleErrors.InvalidVin"/>.</returns>
    public static Result<Vin?> CreateOptional(string? rawVin)
    {
        if (string.IsNullOrWhiteSpace(rawVin))
        {
            return Result.Success<Vin?>(null);
        }

        Result<Vin> created = Create(rawVin);
        return created.IsSuccess
            ? Result.Success<Vin?>(created.Value)
            : Result.Failure<Vin?>(created.Error);
    }

    /// <summary>
    /// Validates and creates a required 17-character ISO 3779 <see cref="Vin"/>.
    /// </summary>
    /// <param name="rawVin">The raw VIN string.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the normalized <see cref="Vin"/> or <see cref="VehicleErrors.InvalidVin"/>.</returns>
    public static Result<Vin> Create(string? rawVin)
    {
        if (string.IsNullOrWhiteSpace(rawVin))
        {
            return Result.Failure<Vin>(VehicleErrors.InvalidVin);
        }

        string normalized = rawVin.Trim().ToUpperInvariant();
        if (normalized.Length != 17)
        {
            return Result.Failure<Vin>(VehicleErrors.InvalidVin);
        }

        foreach (char c in normalized)
        {
            bool isAllowed = (char.IsAsciiLetterUpper(c) && c is not ('I' or 'O' or 'Q'))
                             || char.IsAsciiDigit(c);
            if (!isAllowed)
            {
                return Result.Failure<Vin>(VehicleErrors.InvalidVin);
            }
        }

        return Result.Success(new Vin(normalized));
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>
/// Value object representing a normalized vehicle registration / license plate.
/// </summary>
public sealed record LicensePlate
{
    private LicensePlate(string value)
    {
        Value = value;
    }

    /// <summary>Gets the uppercase normalized license plate string.</summary>
    public string Value { get; }

    /// <summary>Implicitly converts a <see cref="LicensePlate"/> to its underlying string value.</summary>
    /// <param name="plate">The license plate value object.</param>
    [SuppressMessage("Usage", "CA2225:Operator overloads have named alternates", Justification = "Value and ToString() provide explicit access.")]
    [return: NotNullIfNotNull(nameof(plate))]
    public static implicit operator string?(LicensePlate? plate) => plate?.Value;

    /// <summary>
    /// Validates and creates an optional <see cref="LicensePlate"/> (returns <see langword="null"/> when input is blank).
    /// </summary>
    /// <param name="rawPlate">The raw license plate input.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the normalized <see cref="LicensePlate"/> (or <see langword="null"/>) or <see cref="VehicleErrors.InvalidLicensePlate"/>.</returns>
    public static Result<LicensePlate?> CreateOptional(string? rawPlate)
    {
        if (string.IsNullOrWhiteSpace(rawPlate))
        {
            return Result.Success<LicensePlate?>(null);
        }

        Result<LicensePlate> created = Create(rawPlate);
        return created.IsSuccess
            ? Result.Success<LicensePlate?>(created.Value)
            : Result.Failure<LicensePlate?>(created.Error);
    }

    /// <summary>
    /// Validates and creates a required <see cref="LicensePlate"/>.
    /// </summary>
    /// <param name="rawPlate">The raw license plate input.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the normalized <see cref="LicensePlate"/> or <see cref="VehicleErrors.InvalidLicensePlate"/>.</returns>
    public static Result<LicensePlate> Create(string? rawPlate)
    {
        if (string.IsNullOrWhiteSpace(rawPlate))
        {
            return Result.Failure<LicensePlate>(VehicleErrors.InvalidLicensePlate);
        }

        string normalized = rawPlate.Trim().ToUpperInvariant();
        if (normalized.Length is < 2 or > 15)
        {
            return Result.Failure<LicensePlate>(VehicleErrors.InvalidLicensePlate);
        }

        bool validChars = normalized.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-');
        return validChars
            ? Result.Success(new LicensePlate(normalized))
            : Result.Failure<LicensePlate>(VehicleErrors.InvalidLicensePlate);
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
