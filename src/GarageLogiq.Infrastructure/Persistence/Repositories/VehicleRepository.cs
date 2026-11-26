using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence.Repositories;

internal sealed class VehicleRepository(ApplicationDbContext dbContext) : IVehicleRepository
{
    public Task<Vehicle?> GetByIdAsync(Guid vehicleId, CancellationToken cancellationToken = default) =>
        dbContext.Vehicles.FirstOrDefaultAsync(v => v.Id == vehicleId, cancellationToken);

    public async Task<bool> ExistsWithVinForOwnerAsync(
        Guid ownerId,
        Vin vin,
        Guid? excludeVehicleId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Vehicle> query = dbContext.Vehicles
            .AsNoTracking()
            .Where(v => v.OwnerId == ownerId && v.Vin == vin);

        if (excludeVehicleId.HasValue)
        {
            query = query.Where(v => v.Id != excludeVehicleId.Value);
        }

        return await query.AnyAsync(cancellationToken);
    }

    public void Add(Vehicle vehicle) => dbContext.Vehicles.Add(vehicle);

    public void Remove(Vehicle vehicle) => dbContext.Vehicles.Remove(vehicle);

    public async Task<VehicleDetailResponse?> GetDetailForUserAsync(
        Guid vehicleId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        Vehicle? vehicle = await dbContext.Vehicles
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == vehicleId && v.OwnerId == userId, cancellationToken);

        return vehicle is null ? null : VehicleDetailResponse.FromDomain(vehicle);
    }

    public async Task<PagedList<VehicleSummaryResponse>> GetPageForUserAsync(
        Guid userId,
        bool includeArchived,
        string? searchTerm,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Vehicle> query = dbContext.Vehicles
            .AsNoTracking()
            .Where(v => v.OwnerId == userId);

        if (!includeArchived)
        {
            query = query.Where(v => !v.IsArchived);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string pattern = $"%{searchTerm.Trim()}%";
            query = query.Where(v =>
                EF.Functions.ILike(v.Name, pattern) ||
                EF.Functions.ILike(v.Make, pattern) ||
                EF.Functions.ILike(v.Model, pattern) ||
                (v.LicensePlate != null && EF.Functions.ILike(v.LicensePlate, pattern)));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        List<Vehicle> vehicles = await query
            .OrderBy(v => v.IsArchived)
            .ThenByDescending(v => v.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        List<VehicleSummaryResponse> items = vehicles
            .Select(v => new VehicleSummaryResponse(
                v.Id,
                v.Name,
                v.Make,
                v.Model,
                v.ManufactureYear,
                v.LicensePlate?.Value,
                v.PrimaryFuelType.ToString(),
                v.SecondaryFuelType?.ToString(),
                v.BaseCurrency.Value,
                v.CurrentOdometer.Kilometers,
                v.IsArchived))
            .ToList();

        return new PagedList<VehicleSummaryResponse>(items, page, pageSize, totalCount);
    }
}
