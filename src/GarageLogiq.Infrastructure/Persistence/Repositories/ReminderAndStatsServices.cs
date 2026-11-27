using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Features.Stats;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence.Repositories;

internal sealed class ReminderRepository(ApplicationDbContext dbContext) : IReminderRepository
{
    public Task<MaintenanceReminder?> GetByIdAsync(
        Guid vehicleId,
        Guid reminderId,
        CancellationToken cancellationToken = default) =>
        dbContext.MaintenanceReminders
            .FirstOrDefaultAsync(r => r.VehicleId == vehicleId && r.Id == reminderId, cancellationToken);

    public Task<List<MaintenanceReminder>> GetListForVehicleAsync(
        Guid vehicleId,
        bool includeCompleted,
        CancellationToken cancellationToken = default)
    {
        IQueryable<MaintenanceReminder> query = dbContext.MaintenanceReminders
            .AsNoTracking()
            .Where(r => r.VehicleId == vehicleId);

        if (!includeCompleted)
        {
            query = query.Where(r => !r.IsCompleted);
        }

        return query
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public void Add(MaintenanceReminder reminder) => dbContext.MaintenanceReminders.Add(reminder);

    public void Remove(MaintenanceReminder reminder) => dbContext.MaintenanceReminders.Remove(reminder);
}

internal sealed class VehicleStatsQueryService(ApplicationDbContext dbContext) : IVehicleStatsQueryService
{
    public async Task<VehicleStatsResponse> GetVehicleStatsAsync(
        Vehicle vehicle,
        DateOnly todayUtc,
        CancellationToken cancellationToken = default)
    {
        var fuelingProjections = await dbContext.FuelingRecords
            .AsNoTracking()
            .Where(f => f.VehicleId == vehicle.Id)
            .Select(f => new
            {
                f.FuelType,
                f.Unit,
                f.Quantity,
                BaseAmount = f.Cost.BaseAmount,
                f.ConsumptionPer100Km,
                Year = f.FueledAtUtc.Year
            })
            .ToListAsync(cancellationToken);

        var maintenanceProjections = await dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(m => m.VehicleId == vehicle.Id)
            .Select(m => new
            {
                m.Category,
                BaseAmount = m.Cost.BaseAmount,
                Year = m.PerformedOn.Year
            })
            .ToListAsync(cancellationToken);

        List<MaintenanceReminder> activeReminders = await dbContext.MaintenanceReminders
            .AsNoTracking()
            .Where(r => r.VehicleId == vehicle.Id && !r.IsCompleted)
            .ToListAsync(cancellationToken);

        int trackedDistanceKm = Math.Max(0, vehicle.CurrentOdometer.Kilometers - vehicle.InitialOdometer.Kilometers);
        decimal totalFuelingCost = Math.Round(fuelingProjections.Sum(f => f.BaseAmount), 2, MidpointRounding.AwayFromZero);
        decimal totalMaintenanceCost = Math.Round(maintenanceProjections.Sum(m => m.BaseAmount), 2, MidpointRounding.AwayFromZero);
        decimal totalOperatingCost = totalFuelingCost + totalMaintenanceCost;

        decimal? fuelCostPerKm = trackedDistanceKm > 0
            ? Math.Round(totalFuelingCost / trackedDistanceKm, 2, MidpointRounding.AwayFromZero)
            : null;

        decimal? maintCostPerKm = trackedDistanceKm > 0
            ? Math.Round(totalMaintenanceCost / trackedDistanceKm, 2, MidpointRounding.AwayFromZero)
            : null;

        decimal? totalCostPerKm = trackedDistanceKm > 0
            ? Math.Round(totalOperatingCost / trackedDistanceKm, 2, MidpointRounding.AwayFromZero)
            : null;

        List<FuelTypeStatsResponse> fuelByType = fuelingProjections
            .GroupBy(f => new { f.FuelType, f.Unit })
            .OrderBy(g => g.Key.FuelType)
            .Select(g =>
            {
                decimal[] consumptions = g
                    .Where(x => x.ConsumptionPer100Km.HasValue)
                    .Select(x => x.ConsumptionPer100Km!.Value)
                    .ToArray();

                decimal? avg = consumptions.Length > 0
                    ? Math.Round(consumptions.Average(), 2, MidpointRounding.AwayFromZero)
                    : null;

                decimal? min = consumptions.Length > 0 ? consumptions.Min() : null;
                decimal? max = consumptions.Length > 0 ? consumptions.Max() : null;

                return new FuelTypeStatsResponse(
                    g.Key.FuelType.ToString(),
                    g.Key.Unit.ToString(),
                    g.Count(),
                    Math.Round(g.Sum(x => x.Quantity), 3, MidpointRounding.AwayFromZero),
                    Math.Round(g.Sum(x => x.BaseAmount), 2, MidpointRounding.AwayFromZero),
                    avg,
                    min,
                    max);
            })
            .ToList();

        List<CategoryCostBreakdownResponse> maintenanceByCategory = maintenanceProjections
            .GroupBy(m => m.Category)
            .Select(g =>
            {
                decimal categorySum = Math.Round(g.Sum(x => x.BaseAmount), 2, MidpointRounding.AwayFromZero);
                decimal share = totalMaintenanceCost > 0m
                    ? Math.Round((categorySum / totalMaintenanceCost) * 100m, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                return new CategoryCostBreakdownResponse(
                    g.Key.ToString(),
                    g.Count(),
                    categorySum,
                    share);
            })
            .OrderByDescending(c => c.TotalBaseCost)
            .ToList();

        int[] allYears = fuelingProjections.Select(f => f.Year)
            .Concat(maintenanceProjections.Select(m => m.Year))
            .Distinct()
            .OrderBy(y => y)
            .ToArray();

        List<YearlyCostBreakdownResponse> yearlyCosts = allYears
            .Select(year =>
            {
                decimal fuelYear = Math.Round(
                    fuelingProjections.Where(f => f.Year == year).Sum(f => f.BaseAmount),
                    2,
                    MidpointRounding.AwayFromZero);

                decimal maintYear = Math.Round(
                    maintenanceProjections.Where(m => m.Year == year).Sum(m => m.BaseAmount),
                    2,
                    MidpointRounding.AwayFromZero);

                return new YearlyCostBreakdownResponse(year, fuelYear, maintYear, fuelYear + maintYear);
            })
            .ToList();

        int overdueCount = 0;
        int dueSoonCount = 0;
        int upcomingCount = 0;

        foreach (MaintenanceReminder reminder in activeReminders)
        {
            switch (reminder.EvaluateStatus(vehicle.CurrentOdometer, todayUtc))
            {
                case ReminderStatus.Overdue:
                    overdueCount++;
                    break;
                case ReminderStatus.DueSoon:
                    dueSoonCount++;
                    break;
                case ReminderStatus.Upcoming:
                    upcomingCount++;
                    break;
            }
        }

        var remindersOverview = new RemindersOverviewResponse(
            activeReminders.Count,
            overdueCount,
            dueSoonCount,
            upcomingCount);

        return new VehicleStatsResponse(
            vehicle.Id,
            vehicle.BaseCurrency.Value,
            vehicle.InitialOdometer.Kilometers,
            vehicle.CurrentOdometer.Kilometers,
            trackedDistanceKm,
            fuelingProjections.Count,
            maintenanceProjections.Count,
            totalFuelingCost,
            totalMaintenanceCost,
            totalOperatingCost,
            fuelCostPerKm,
            maintCostPerKm,
            totalCostPerKm,
            fuelByType,
            maintenanceByCategory,
            yearlyCosts,
            remindersOverview);
    }
}
