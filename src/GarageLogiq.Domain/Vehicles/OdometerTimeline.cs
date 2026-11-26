using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Vehicles;

/// <summary>
/// Represents the closest known odometer readings immediately preceding and succeeding a candidate timestamp
/// along a vehicle's operational timeline.
/// </summary>
/// <param name="LowerBound">Highest odometer reading recorded strictly before the candidate timestamp, if any.</param>
/// <param name="UpperBound">Lowest odometer reading recorded strictly after the candidate timestamp, if any.</param>
public readonly record struct OdometerTimelineBounds(Odometer? LowerBound, Odometer? UpperBound);

/// <summary>
/// Structured domain errors returned when an operational record violates chronological odometer monotonicity.
/// </summary>
public static class OdometerTimelineErrors
{
    /// <summary>Creates an error indicating the reading is below the vehicle's initial odometer.</summary>
    /// <param name="initialKm">The vehicle's initial odometer in kilometers.</param>
    /// <returns>A business-rule <see cref="Error"/>.</returns>
    public static Error BelowInitialOdometer(int initialKm) => Error.Problem(
        "Odometer.BelowInitialOdometer",
        $"Odometer reading cannot be lower than the vehicle's initial odometer ({initialKm} km).");

    /// <summary>Creates an error indicating the reading is lower than an earlier historical record.</summary>
    /// <param name="precedingKm">The earlier record's odometer reading in kilometers.</param>
    /// <returns>A business-rule <see cref="Error"/>.</returns>
    public static Error BelowPrecedingRecord(int precedingKm) => Error.Problem(
        "Odometer.BelowPrecedingRecord",
        $"Odometer reading cannot be lower than an earlier recorded event ({precedingKm} km).");

    /// <summary>Creates an error indicating a backdated reading exceeds a later historical record.</summary>
    /// <param name="subsequentKm">The later record's odometer reading in kilometers.</param>
    /// <returns>A business-rule <see cref="Error"/>.</returns>
    public static Error AboveSubsequentRecord(int subsequentKm) => Error.Problem(
        "Odometer.AboveSubsequentRecord",
        $"Backdated odometer reading cannot exceed a later recorded event ({subsequentKm} km).");
}

/// <summary>
/// Validates chronological monotonicity of vehicle odometer readings while permitting backdated historical entries.
/// </summary>
public static class OdometerTimelineValidator
{
    /// <summary>
    /// Verifies that <paramref name="candidateOdometer"/> is at least <see cref="Vehicle.InitialOdometer"/>
    /// and lies within <paramref name="bounds"/> determined by neighboring historical records.
    /// </summary>
    /// <param name="vehicle">The owning vehicle aggregate.</param>
    /// <param name="candidateOdometer">The candidate odometer reading of the new or updated record.</param>
    /// <param name="bounds">The chronologically neighboring odometer bounds.</param>
    /// <returns>A <see cref="Result"/> indicating timeline consistency or a specific domain violation.</returns>
    public static Result Validate(
        Vehicle vehicle,
        Odometer candidateOdometer,
        OdometerTimelineBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(vehicle);

        if (candidateOdometer < vehicle.InitialOdometer)
        {
            return Result.Failure(OdometerTimelineErrors.BelowInitialOdometer(vehicle.InitialOdometer.Kilometers));
        }

        if (bounds.LowerBound.HasValue && candidateOdometer < bounds.LowerBound.Value)
        {
            return Result.Failure(OdometerTimelineErrors.BelowPrecedingRecord(bounds.LowerBound.Value.Kilometers));
        }

        if (bounds.UpperBound.HasValue && candidateOdometer > bounds.UpperBound.Value)
        {
            return Result.Failure(OdometerTimelineErrors.AboveSubsequentRecord(bounds.UpperBound.Value.Kilometers));
        }

        return Result.Success();
    }
}
