using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Maintenance;
using GarageLogiq.Domain.Maintenance;

namespace GarageLogiq.Application.Abstractions.Repositories;

/// <summary>
/// Supported sort fields for paginated maintenance history queries.
/// </summary>
public enum MaintenanceSortField
{
    /// <summary>Sort by <c>PerformedOn</c> date (and odometer tie-breaker).</summary>
    Date = 0,

    /// <summary>Sort by <c>Odometer</c> reading.</summary>
    Odometer = 1,

    /// <summary>Sort by settled <c>BaseAmount</c> in the vehicle's base currency.</summary>
    Cost = 2
}

/// <summary>
/// Repository abstraction for persisting <see cref="MaintenanceRecord"/> aggregates/entities
/// and executing filtered, sorted read projections.
/// </summary>
public interface IMaintenanceRepository
{
    /// <summary>Retrieves a tracked maintenance record including its child line items.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="recordId">The maintenance record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The tracked <see cref="MaintenanceRecord"/> or <see langword="null"/>.</returns>
    Task<MaintenanceRecord?> GetByIdWithItemsAsync(
        Guid vehicleId,
        Guid recordId,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a new maintenance record (and its child items) for insertion.</summary>
    /// <param name="record">The maintenance record to add.</param>
    void Add(MaintenanceRecord record);

    /// <summary>Marks a maintenance record (and its child items) for deletion.</summary>
    /// <param name="record">The maintenance record to remove.</param>
    void Remove(MaintenanceRecord record);

    /// <summary>Projects detailed read-only information (including ordered items) for a single maintenance record.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="recordId">The maintenance record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The projected <see cref="MaintenanceDetailResponse"/> or <see langword="null"/>.</returns>
    Task<MaintenanceDetailResponse?> GetDetailAsync(
        Guid vehicleId,
        Guid recordId,
        CancellationToken cancellationToken = default);

    /// <summary>Projects a paginated, filtered, and sorted list of maintenance summaries for a vehicle.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="category">Optional maintenance category filter.</param>
    /// <param name="fromDate">Optional inclusive start date filter.</param>
    /// <param name="toDate">Optional inclusive end date filter.</param>
    /// <param name="searchTerm">Optional substring filter on title, workshop name, or notes.</param>
    /// <param name="sortBy">The field to sort by.</param>
    /// <param name="sortDescending">Whether to sort in descending order.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A paginated list of <see cref="MaintenanceSummaryResponse"/> items.</returns>
    Task<PagedList<MaintenanceSummaryResponse>> GetPageAsync(
        Guid vehicleId,
        MaintenanceCategory? category,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? searchTerm,
        MaintenanceSortField sortBy,
        bool sortDescending,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
