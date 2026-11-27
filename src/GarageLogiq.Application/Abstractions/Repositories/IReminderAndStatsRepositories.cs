using GarageLogiq.Application.Features.Stats;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Abstractions.Repositories;

/// <summary>
/// Repository abstraction for persisting and querying <see cref="MaintenanceReminder"/> entities.
/// </summary>
public interface IReminderRepository
{
    /// <summary>Retrieves a tracked maintenance reminder belonging to the specified vehicle.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="reminderId">The reminder identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The tracked <see cref="MaintenanceReminder"/> or <see langword="null"/>.</returns>
    Task<MaintenanceReminder?> GetByIdAsync(
        Guid vehicleId,
        Guid reminderId,
        CancellationToken cancellationToken = default);

    /// <summary>Retrieves read-only reminders for a vehicle, optionally including completed reminders.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="includeCompleted">Whether fulfilled reminders should be included.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A list of <see cref="MaintenanceReminder"/> entities.</returns>
    Task<List<MaintenanceReminder>> GetListForVehicleAsync(
        Guid vehicleId,
        bool includeCompleted,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a new maintenance reminder for insertion.</summary>
    /// <param name="reminder">The reminder entity to add.</param>
    void Add(MaintenanceReminder reminder);

    /// <summary>Marks a maintenance reminder for permanent deletion.</summary>
    /// <param name="reminder">The reminder entity to remove.</param>
    void Remove(MaintenanceReminder reminder);
}

/// <summary>
/// Read-only CQRS query service that aggregates Total Cost of Ownership (TCO), fuel consumption,
/// category breakdowns, yearly expenses, and reminder urgency counts for a vehicle.
/// </summary>
public interface IVehicleStatsQueryService
{
    /// <summary>
    /// Computes comprehensive operating cost and consumption statistics in the vehicle's base currency.
    /// </summary>
    /// <param name="vehicle">The authorized vehicle aggregate.</param>
    /// <param name="todayUtc">The current UTC calendar date used to evaluate reminder urgency.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The aggregated <see cref="VehicleStatsResponse"/>.</returns>
    Task<VehicleStatsResponse> GetVehicleStatsAsync(
        Vehicle vehicle,
        DateOnly todayUtc,
        CancellationToken cancellationToken = default);
}
