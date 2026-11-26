using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Authorization;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Vehicles;
using GarageLogiq.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Authorization;

/// <summary>
/// Evaluates vehicle ownership and access permissions against PostgreSQL.
/// Returns <c>NotFound</c> whenever a vehicle does not exist or the caller lacks access to prevent IDOR enumeration.
/// </summary>
internal sealed class VehicleAccessService(
    ICurrentUser currentUser,
    ApplicationDbContext dbContext) : IVehicleAccessService
{
    public async Task<Result<Vehicle>> GetAuthorizedVehicleAsync(
        Guid vehicleId,
        VehicleAccessLevel requiredLevel,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated)
        {
            return Result.Failure<Vehicle>(VehicleErrors.NotFound(vehicleId));
        }

        // In v1, ownership grants Read, Write, and Manage access.
        // Future shared-garage membership checks plug in here without altering handlers.
        Vehicle? vehicle = await dbContext.Vehicles
            .FirstOrDefaultAsync(v => v.Id == vehicleId && v.OwnerId == currentUser.UserId, cancellationToken);

        return vehicle is null
            ? Result.Failure<Vehicle>(VehicleErrors.NotFound(vehicleId))
            : Result.Success(vehicle);
    }

    public async Task<Result> AuthorizeAccessAsync(
        Guid vehicleId,
        VehicleAccessLevel requiredLevel,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated)
        {
            return Result.Failure(VehicleErrors.NotFound(vehicleId));
        }

        bool hasAccess = await dbContext.Vehicles
            .AsNoTracking()
            .AnyAsync(v => v.Id == vehicleId && v.OwnerId == currentUser.UserId, cancellationToken);

        return hasAccess
            ? Result.Success()
            : Result.Failure(VehicleErrors.NotFound(vehicleId));
    }
}
