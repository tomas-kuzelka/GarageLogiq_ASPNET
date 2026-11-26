using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Fuelings;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Abstractions.Repositories;

/// <summary>
/// Repository abstraction for persisting <see cref="FuelingRecord"/> entities, recalculating consumption chains,
/// and executing paginated read projections.
/// </summary>
public interface IFuelingRepository
{
    /// <summary>Retrieves a tracked fueling record belonging to the specified vehicle.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="fuelingId">The fueling record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The tracked <see cref="FuelingRecord"/> or <see langword="null"/>.</returns>
    Task<FuelingRecord?> GetByIdAsync(
        Guid vehicleId,
        Guid fuelingId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves all tracked fueling records of the specified <paramref name="fuelType"/> for a vehicle
    /// so full-to-full consumption segments can be recalculated consistently.
    /// </summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="fuelType">The fuel or energy type chain to load.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A list of tracked <see cref="FuelingRecord"/> instances.</returns>
    Task<List<FuelingRecord>> GetTrackedChainAsync(
        Guid vehicleId,
        FuelType fuelType,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a new fueling record for insertion.</summary>
    /// <param name="record">The fueling record to add.</param>
    void Add(FuelingRecord record);

    /// <summary>Marks a fueling record for permanent deletion.</summary>
    /// <param name="record">The fueling record to remove.</param>
    void Remove(FuelingRecord record);

    /// <summary>Projects a single read-only fueling record response.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="fuelingId">The fueling record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The projected <see cref="FuelingResponse"/> or <see langword="null"/>.</returns>
    Task<FuelingResponse?> GetDetailAsync(
        Guid vehicleId,
        Guid fuelingId,
        CancellationToken cancellationToken = default);

    /// <summary>Projects a paginated and filtered list of fueling records for a vehicle.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="fuelType">Optional fuel type filter.</param>
    /// <param name="fromUtc">Optional inclusive lower timestamp bound.</param>
    /// <param name="toUtc">Optional inclusive upper timestamp bound.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A paginated list of <see cref="FuelingResponse"/> items.</returns>
    Task<PagedList<FuelingResponse>> GetPageAsync(
        Guid vehicleId,
        FuelType? fuelType,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
