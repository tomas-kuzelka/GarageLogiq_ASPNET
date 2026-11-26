using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Abstractions.Authorization;

/// <summary>
/// Granular access levels used to authorize operations on a vehicle, designed to seamlessly support
/// future family or fleet vehicle sharing (<c>Viewer</c>, <c>Driver</c>, <c>Owner</c>) without modifying use-case handlers.
/// </summary>
public enum VehicleAccessLevel
{
    /// <summary>Read-only access to vehicle details, history, attachments, and statistics.</summary>
    Read = 1,

    /// <summary>Operational write access to update vehicle details, odometer, fuelings, maintenance, and reminders.</summary>
    Write = 2,

    /// <summary>Full ownership access required for archiving or permanently deleting a vehicle.</summary>
    Manage = 3
}

/// <summary>
/// Centralizes authorization checks for vehicle resources and enforces anti-IDOR <c>404 Not Found</c> semantics.
/// </summary>
public interface IVehicleAccessService
{
    /// <summary>
    /// Loads a tracked <see cref="Vehicle"/> aggregate if and only if the current user holds at least
    /// <paramref name="requiredLevel"/> permissions; otherwise returns <see cref="VehicleErrors.NotFound"/>.
    /// </summary>
    /// <param name="vehicleId">The target vehicle identifier.</param>
    /// <param name="requiredLevel">The minimum required access level.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the authorized <see cref="Vehicle"/> or a not-found error.</returns>
    Task<Result<Vehicle>> GetAuthorizedVehicleAsync(
        Guid vehicleId,
        VehicleAccessLevel requiredLevel,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies without tracking that the current user holds at least <paramref name="requiredLevel"/> permissions
    /// on the specified vehicle; otherwise returns <see cref="VehicleErrors.NotFound"/>.
    /// </summary>
    /// <param name="vehicleId">The target vehicle identifier.</param>
    /// <param name="requiredLevel">The minimum required access level.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A <see cref="Result"/> indicating whether access is granted.</returns>
    Task<Result> AuthorizeAccessAsync(
        Guid vehicleId,
        VehicleAccessLevel requiredLevel,
        CancellationToken cancellationToken = default);
}
