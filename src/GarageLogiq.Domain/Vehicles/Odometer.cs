using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Vehicles;

/// <summary>
/// Value object representing a non-negative vehicle odometer reading in whole kilometers.
/// </summary>
public readonly record struct Odometer : IComparable<Odometer>
{
    private Odometer(int kilometers)
    {
        Kilometers = kilometers;
    }

    /// <summary>Gets the odometer distance in whole kilometers.</summary>
    public int Kilometers { get; }

    /// <summary>Determines whether the left odometer reading is strictly less than the right.</summary>
    /// <param name="left">The left reading.</param>
    /// <param name="right">The right reading.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> is less than <paramref name="right"/>.</returns>
    public static bool operator <(Odometer left, Odometer right) => left.Kilometers < right.Kilometers;

    /// <summary>Determines whether the left odometer reading is less than or equal to the right.</summary>
    /// <param name="left">The left reading.</param>
    /// <param name="right">The right reading.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> is less than or equal to <paramref name="right"/>.</returns>
    public static bool operator <=(Odometer left, Odometer right) => left.Kilometers <= right.Kilometers;

    /// <summary>Determines whether the left odometer reading is strictly greater than the right.</summary>
    /// <param name="left">The left reading.</param>
    /// <param name="right">The right reading.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> is greater than <paramref name="right"/>.</returns>
    public static bool operator >(Odometer left, Odometer right) => left.Kilometers > right.Kilometers;

    /// <summary>Determines whether the left odometer reading is greater than or equal to the right.</summary>
    /// <param name="left">The left reading.</param>
    /// <param name="right">The right reading.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> is greater than or equal to <paramref name="right"/>.</returns>
    public static bool operator >=(Odometer left, Odometer right) => left.Kilometers >= right.Kilometers;

    /// <summary>
    /// Validates and creates an <see cref="Odometer"/> value object.
    /// </summary>
    /// <param name="kilometers">The distance in whole kilometers (<c>0..9,999,999</c>).</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the <see cref="Odometer"/> or <see cref="VehicleErrors.InvalidOdometer"/>.</returns>
    public static Result<Odometer> Create(int kilometers) =>
        kilometers is < 0 or > VehicleErrors.MaxOdometerKm
            ? Result.Failure<Odometer>(VehicleErrors.InvalidOdometer)
            : Result.Success(new Odometer(kilometers));

    /// <inheritdoc />
    public int CompareTo(Odometer other) => Kilometers.CompareTo(other.Kilometers);

    /// <inheritdoc />
    public override string ToString() => $"{Kilometers} km";
}
