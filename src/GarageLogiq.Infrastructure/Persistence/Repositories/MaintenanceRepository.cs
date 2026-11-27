using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Maintenance;
using GarageLogiq.Domain.Maintenance;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence.Repositories;

internal sealed class MaintenanceRepository(ApplicationDbContext dbContext) : IMaintenanceRepository
{
    public Task<MaintenanceRecord?> GetByIdWithItemsAsync(
        Guid vehicleId,
        Guid recordId,
        CancellationToken cancellationToken = default) =>
        dbContext.MaintenanceRecords
            .Include(m => m.Items)
            .FirstOrDefaultAsync(m => m.VehicleId == vehicleId && m.Id == recordId, cancellationToken);

    public void Add(MaintenanceRecord record) => dbContext.MaintenanceRecords.Add(record);

    public void Remove(MaintenanceRecord record) => dbContext.MaintenanceRecords.Remove(record);

    public async Task<MaintenanceDetailResponse?> GetDetailAsync(
        Guid vehicleId,
        Guid recordId,
        CancellationToken cancellationToken = default)
    {
        MaintenanceRecord? record = await dbContext.MaintenanceRecords
            .AsNoTracking()
            .Include(m => m.Items)
            .FirstOrDefaultAsync(m => m.VehicleId == vehicleId && m.Id == recordId, cancellationToken);

        return record is null ? null : MaintenanceDetailResponse.FromDomain(record);
    }

    public async Task<PagedList<MaintenanceSummaryResponse>> GetPageAsync(
        Guid vehicleId,
        MaintenanceCategory? category,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? searchTerm,
        MaintenanceSortField sortBy,
        bool sortDescending,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<MaintenanceRecord> query = dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(m => m.VehicleId == vehicleId);

        if (category.HasValue)
        {
            query = query.Where(m => m.Category == category.Value);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(m => m.PerformedOn >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(m => m.PerformedOn <= toDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string pattern = $"%{searchTerm.Trim()}%";
            query = query.Where(m =>
                EF.Functions.ILike(m.Title, pattern) ||
                (m.WorkshopName != null && EF.Functions.ILike(m.WorkshopName, pattern)) ||
                (m.Notes != null && EF.Functions.ILike(m.Notes, pattern)));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        IOrderedQueryable<MaintenanceRecord> ordered = (sortBy, sortDescending) switch
        {
            (MaintenanceSortField.Odometer, true) => query.OrderByDescending(m => m.Odometer).ThenByDescending(m => m.PerformedOn),
            (MaintenanceSortField.Odometer, false) => query.OrderBy(m => m.Odometer).ThenBy(m => m.PerformedOn),
            (MaintenanceSortField.Cost, true) => query.OrderByDescending(m => m.Cost.BaseAmount).ThenByDescending(m => m.PerformedOn),
            (MaintenanceSortField.Cost, false) => query.OrderBy(m => m.Cost.BaseAmount).ThenBy(m => m.PerformedOn),
            (_, false) => query.OrderBy(m => m.PerformedOn).ThenBy(m => m.Odometer),
            _ => query.OrderByDescending(m => m.PerformedOn).ThenByDescending(m => m.Odometer)
        };

        List<MaintenanceSummaryResponse> items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new MaintenanceSummaryResponse(
                m.Id,
                m.VehicleId,
                m.CompletedReminderId,
                m.PerformedOn,
                m.Odometer.Kilometers,
                m.Category.ToString(),
                m.Title,
                m.Cost.OriginalAmount,
                m.Cost.OriginalCurrency.Value,
                m.Cost.BaseAmount,
                m.WorkshopName,
                m.Items.Count))
            .ToListAsync(cancellationToken);

        return new PagedList<MaintenanceSummaryResponse>(items, page, pageSize, totalCount);
    }
}
