using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Abstractions.Repositories;

/// <summary>
/// Repository abstraction for persisting <see cref="Vehicle"/> aggregates and executing optimized read projections.
/// </summary>
public interface IVehicleRepository
{
    /// <summary>Retrieves a tracked vehicle aggregate by its identifier.</summary>
    /// <param name="vehicleId">The vehicle identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The matching <see cref="Vehicle"/> or <see langword="null"/>.</returns>
    Task<Vehicle?> GetByIdAsync(Guid vehicleId, CancellationToken cancellationToken = default);

    /// <summary>Checks whether the specified owner already has another vehicle registered with the same VIN.</summary>
    /// <param name="ownerId">The owner's user identifier.</param>
    /// <param name="vin">The normalized VIN value object.</param>
    /// <param name="excludeVehicleId">Optional vehicle identifier to exclude during update checks.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns><see langword="true"/> if a duplicate VIN exists for the owner; otherwise, <see langword="false"/>.</returns>
    Task<bool> ExistsWithVinForOwnerAsync(
        Guid ownerId,
        Vin vin,
        Guid? excludeVehicleId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a new vehicle aggregate for insertion.</summary>
    /// <param name="vehicle">The vehicle aggregate to add.</param>
    void Add(Vehicle vehicle);

    /// <summary>Marks a vehicle aggregate for permanent deletion.</summary>
    /// <param name="vehicle">The vehicle aggregate to remove.</param>
    void Remove(Vehicle vehicle);

    /// <summary>Projects detailed read-only information for a vehicle accessible to the specified user.</summary>
    /// <param name="vehicleId">The vehicle identifier.</param>
    /// <param name="userId">The requesting user identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The projected <see cref="VehicleDetailResponse"/> or <see langword="null"/>.</returns>
    Task<VehicleDetailResponse?> GetDetailForUserAsync(
        Guid vehicleId,
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>Projects a paginated list of vehicles accessible to the specified user.</summary>
    /// <param name="userId">The requesting user identifier.</param>
    /// <param name="includeArchived">Whether archived vehicles should be included alongside active ones.</param>
    /// <param name="searchTerm">Optional substring filter applied to name, make, model, or license plate.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A paginated list of <see cref="VehicleSummaryResponse"/> items.</returns>
    Task<PagedList<VehicleSummaryResponse>> GetPageForUserAsync(
        Guid userId,
        bool includeArchived,
        string? searchTerm,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
