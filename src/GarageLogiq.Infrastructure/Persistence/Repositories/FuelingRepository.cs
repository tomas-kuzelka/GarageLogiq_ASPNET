using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Fuelings;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence.Repositories;

internal sealed class FuelingRepository(ApplicationDbContext dbContext) : IFuelingRepository
{
    public Task<FuelingRecord?> GetByIdAsync(
        Guid vehicleId,
        Guid fuelingId,
        CancellationToken cancellationToken = default) =>
        dbContext.FuelingRecords
            .FirstOrDefaultAsync(f => f.VehicleId == vehicleId && f.Id == fuelingId, cancellationToken);

    public Task<List<FuelingRecord>> GetTrackedChainAsync(
        Guid vehicleId,
        FuelType fuelType,
        CancellationToken cancellationToken = default) =>
        dbContext.FuelingRecords
            .Where(f => f.VehicleId == vehicleId && f.FuelType == fuelType)
            .OrderBy(f => f.FueledAtUtc)
            .ThenBy(f => f.Odometer)
            .ToListAsync(cancellationToken);

    public void Add(FuelingRecord record) => dbContext.FuelingRecords.Add(record);

    public void Remove(FuelingRecord record) => dbContext.FuelingRecords.Remove(record);

    public async Task<FuelingResponse?> GetDetailAsync(
        Guid vehicleId,
        Guid fuelingId,
        CancellationToken cancellationToken = default)
    {
        FuelingRecord? record = await dbContext.FuelingRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.VehicleId == vehicleId && f.Id == fuelingId, cancellationToken);

        return record is null ? null : FuelingResponse.FromDomain(record);
    }

    public async Task<PagedList<FuelingResponse>> GetPageAsync(
        Guid vehicleId,
        FuelType? fuelType,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<FuelingRecord> query = dbContext.FuelingRecords
            .AsNoTracking()
            .Where(f => f.VehicleId == vehicleId);

        if (fuelType.HasValue)
        {
            query = query.Where(f => f.FuelType == fuelType.Value);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(f => f.FueledAtUtc >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(f => f.FueledAtUtc <= toUtc.Value);
        }

        int totalCount = await query.CountAsync(cancellationToken);

        List<FuelingRecord> records = await query
            .OrderByDescending(f => f.FueledAtUtc)
            .ThenByDescending(f => f.Odometer)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        List<FuelingResponse> items = records.Select(FuelingResponse.FromDomain).ToList();

        return new PagedList<FuelingResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed class OdometerTimelineService(ApplicationDbContext dbContext) : IOdometerTimelineService
{
    public async Task<OdometerTimelineBounds> GetBoundsForTimestampAsync(
        Guid vehicleId,
        DateTimeOffset candidateUtc,
        Guid? excludeFuelingId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<FuelingRecord> query = dbContext.FuelingRecords
            .AsNoTracking()
            .Where(f => f.VehicleId == vehicleId);

        if (excludeFuelingId.HasValue)
        {
            query = query.Where(f => f.Id != excludeFuelingId.Value);
        }

        FuelingRecord? lowerFueling = await query
            .Where(f => f.FueledAtUtc < candidateUtc)
            .OrderByDescending(f => f.FueledAtUtc)
            .ThenByDescending(f => f.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        FuelingRecord? upperFueling = await query
            .Where(f => f.FueledAtUtc > candidateUtc)
            .OrderBy(f => f.FueledAtUtc)
            .ThenBy(f => f.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        DateOnly candidateDate = DateOnly.FromDateTime(candidateUtc.UtcDateTime);

        MaintenanceRecord? lowerMaintenance = await dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(m => m.VehicleId == vehicleId && m.PerformedOn < candidateDate)
            .OrderByDescending(m => m.PerformedOn)
            .ThenByDescending(m => m.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        MaintenanceRecord? upperMaintenance = await dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(m => m.VehicleId == vehicleId && m.PerformedOn > candidateDate)
            .OrderBy(m => m.PerformedOn)
            .ThenBy(m => m.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        return new OdometerTimelineBounds(
            MaxOdometer(lowerFueling?.Odometer, lowerMaintenance?.Odometer),
            MinOdometer(upperFueling?.Odometer, upperMaintenance?.Odometer));
    }

    public async Task<OdometerTimelineBounds> GetBoundsForDateAsync(
        Guid vehicleId,
        DateOnly candidateDate,
        Guid? excludeMaintenanceId = null,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset startOfDayUtc = new(candidateDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        DateTimeOffset endOfDayUtc = new(candidateDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        FuelingRecord? lowerFueling = await dbContext.FuelingRecords
            .AsNoTracking()
            .Where(f => f.VehicleId == vehicleId && f.FueledAtUtc < startOfDayUtc)
            .OrderByDescending(f => f.FueledAtUtc)
            .ThenByDescending(f => f.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        FuelingRecord? upperFueling = await dbContext.FuelingRecords
            .AsNoTracking()
            .Where(f => f.VehicleId == vehicleId && f.FueledAtUtc >= endOfDayUtc)
            .OrderBy(f => f.FueledAtUtc)
            .ThenBy(f => f.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        IQueryable<MaintenanceRecord> maintQuery = dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(m => m.VehicleId == vehicleId);

        if (excludeMaintenanceId.HasValue)
        {
            maintQuery = maintQuery.Where(m => m.Id != excludeMaintenanceId.Value);
        }

        MaintenanceRecord? lowerMaintenance = await maintQuery
            .Where(m => m.PerformedOn < candidateDate)
            .OrderByDescending(m => m.PerformedOn)
            .ThenByDescending(m => m.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        MaintenanceRecord? upperMaintenance = await maintQuery
            .Where(m => m.PerformedOn > candidateDate)
            .OrderBy(m => m.PerformedOn)
            .ThenBy(m => m.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        return new OdometerTimelineBounds(
            MaxOdometer(lowerFueling?.Odometer, lowerMaintenance?.Odometer),
            MinOdometer(upperFueling?.Odometer, upperMaintenance?.Odometer));
    }

    public async Task<Odometer?> GetHighestRecordedOdometerAsync(
        Guid vehicleId,
        Guid? excludeFuelingId = null,
        Guid? excludeMaintenanceId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<FuelingRecord> fuelingQuery = dbContext.FuelingRecords
            .AsNoTracking()
            .Where(f => f.VehicleId == vehicleId);

        if (excludeFuelingId.HasValue)
        {
            fuelingQuery = fuelingQuery.Where(f => f.Id != excludeFuelingId.Value);
        }

        FuelingRecord? highestFueling = await fuelingQuery
            .OrderByDescending(f => f.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        IQueryable<MaintenanceRecord> maintQuery = dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(m => m.VehicleId == vehicleId);

        if (excludeMaintenanceId.HasValue)
        {
            maintQuery = maintQuery.Where(m => m.Id != excludeMaintenanceId.Value);
        }

        MaintenanceRecord? highestMaintenance = await maintQuery
            .OrderByDescending(m => m.Odometer)
            .FirstOrDefaultAsync(cancellationToken);

        return MaxOdometer(highestFueling?.Odometer, highestMaintenance?.Odometer);
    }

    private static Odometer? MaxOdometer(Odometer? first, Odometer? second)
    {
        if (!first.HasValue)
        {
            return second;
        }

        if (!second.HasValue)
        {
            return first;
        }

        return first.Value >= second.Value ? first : second;
    }

    private static Odometer? MinOdometer(Odometer? first, Odometer? second)
    {
        if (!first.HasValue)
        {
            return second;
        }

        if (!second.HasValue)
        {
            return first;
        }

        return first.Value <= second.Value ? first : second;
    }
}
