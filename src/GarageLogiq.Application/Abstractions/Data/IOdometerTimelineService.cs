using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Abstractions.Data;

/// <summary>
/// Queries neighboring historical odometer checkpoints across operational records of a vehicle
/// to enforce chronological odometer monotonicity during inserts, updates, and backdated entries.
/// </summary>
public interface IOdometerTimelineService
{
    /// <summary>
    /// Computes lower and upper odometer bounds around <paramref name="candidateUtc"/> for a fueling event.
    /// </summary>
    /// <param name="vehicleId">The target vehicle identifier.</param>
    /// <param name="candidateUtc">The UTC timestamp of the candidate fueling record.</param>
    /// <param name="excludeFuelingId">Optional fueling record identifier to exclude when updating an existing record.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The chronologically neighboring <see cref="OdometerTimelineBounds"/>.</returns>
    Task<OdometerTimelineBounds> GetBoundsForTimestampAsync(
        Guid vehicleId,
        DateTimeOffset candidateUtc,
        Guid? excludeFuelingId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes lower and upper odometer bounds around <paramref name="candidateDate"/> for a date-based maintenance event.
    /// </summary>
    /// <param name="vehicleId">The target vehicle identifier.</param>
    /// <param name="candidateDate">The calendar date of the candidate maintenance record.</param>
    /// <param name="excludeMaintenanceId">Optional maintenance record identifier to exclude when updating an existing record.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The chronologically neighboring <see cref="OdometerTimelineBounds"/>.</returns>
    Task<OdometerTimelineBounds> GetBoundsForDateAsync(
        Guid vehicleId,
        DateOnly candidateDate,
        Guid? excludeMaintenanceId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the highest odometer reading across all persisted operational records of the vehicle,
    /// optionally excluding a record currently being modified or deleted.
    /// </summary>
    /// <param name="vehicleId">The target vehicle identifier.</param>
    /// <param name="excludeFuelingId">Optional fueling record identifier to exclude.</param>
    /// <param name="excludeMaintenanceId">Optional maintenance record identifier to exclude.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The highest persisted <see cref="Odometer"/>, or <see langword="null"/> if no records exist.</returns>
    Task<Odometer?> GetHighestRecordedOdometerAsync(
        Guid vehicleId,
        Guid? excludeFuelingId = null,
        Guid? excludeMaintenanceId = null,
        CancellationToken cancellationToken = default);
}
