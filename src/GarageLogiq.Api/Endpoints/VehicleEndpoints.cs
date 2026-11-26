using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Application.Features.Vehicles.CreateVehicle;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Request payload for updating descriptive and powertrain attributes of an existing vehicle.
/// </summary>
/// <param name="Name">The display name / nickname of the vehicle.</param>
/// <param name="Make">The vehicle manufacturer.</param>
/// <param name="Model">The vehicle model.</param>
/// <param name="ManufactureYear">The manufacture year.</param>
/// <param name="PrimaryFuelType">The primary fuel or energy type.</param>
/// <param name="SecondaryFuelType">Optional secondary fuel or energy type.</param>
/// <param name="InitialOdometerKm">The starting odometer reading in kilometers.</param>
/// <param name="LicensePlate">Optional license plate.</param>
/// <param name="Vin">Optional 17-character ISO 3779 VIN.</param>
/// <param name="Notes">Optional notes.</param>
public sealed record UpdateVehicleRequest(
    string Name,
    string Make,
    string Model,
    int ManufactureYear,
    string PrimaryFuelType,
    string? SecondaryFuelType,
    int InitialOdometerKm,
    string? LicensePlate = null,
    string? Vin = null,
    string? Notes = null);

/// <summary>
/// Request payload for advancing a vehicle's current odometer reading.
/// </summary>
/// <param name="OdometerKm">The new odometer reading in whole kilometers.</param>
public sealed record UpdateVehicleOdometerRequest(int OdometerKm);

/// <summary>
/// Request payload for archiving or restoring a vehicle.
/// </summary>
/// <param name="IsArchived">When <see langword="true"/>, archives the vehicle; when <see langword="false"/>, restores it.</param>
public sealed record SetVehicleArchiveRequest(bool IsArchived = true);

/// <summary>
/// Maps authenticated vehicle management endpoints under <c>/api/v1/vehicles</c>.
/// </summary>
public sealed class VehicleEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/vehicles")
            .WithTags("Vehicles")
            .RequireAuthorization();

        group.MapGet("/", async (
            int? page,
            int? pageSize,
            bool? includeArchived,
            string? search,
            IQueryHandler<GetVehiclesQuery, PagedList<VehicleSummaryResponse>> handler,
            CancellationToken ct) =>
        {
            var query = new GetVehiclesQuery(page ?? 1, pageSize ?? 20, includeArchived ?? false, search);
            Result<PagedList<VehicleSummaryResponse>> result = await handler.HandleAsync(query, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetVehicles")
        .WithSummary("Returns a paginated list of vehicles in the authenticated user's garage.")
        .Produces<PagedList<VehicleSummaryResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/", async (
            CreateVehicleCommand command,
            ICommandHandler<CreateVehicleCommand, VehicleDetailResponse> handler,
            CancellationToken ct) =>
        {
            Result<VehicleDetailResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: created => Results.Created($"/api/v1/vehicles/{created.Id}", created),
                onFailure: ApiResults.Problem);
        })
        .WithName("CreateVehicle")
        .WithSummary("Adds a new vehicle (including optional secondary fuel type and base currency) to the user's garage.")
        .Produces<VehicleDetailResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{vehicleId:guid}", async (
            Guid vehicleId,
            IQueryHandler<GetVehicleByIdQuery, VehicleDetailResponse> handler,
            CancellationToken ct) =>
        {
            Result<VehicleDetailResponse> result = await handler.HandleAsync(new GetVehicleByIdQuery(vehicleId), ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetVehicleById")
        .WithSummary("Returns detailed information about a single vehicle owned by the user.")
        .Produces<VehicleDetailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{vehicleId:guid}", async (
            Guid vehicleId,
            UpdateVehicleRequest request,
            ICommandHandler<UpdateVehicleCommand, VehicleDetailResponse> handler,
            CancellationToken ct) =>
        {
            var command = new UpdateVehicleCommand(
                vehicleId,
                request.Name,
                request.Make,
                request.Model,
                request.ManufactureYear,
                request.PrimaryFuelType,
                request.SecondaryFuelType,
                request.InitialOdometerKm,
                request.LicensePlate,
                request.Vin,
                request.Notes);

            Result<VehicleDetailResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("UpdateVehicle")
        .WithSummary("Updates descriptive and powertrain attributes of an active vehicle.")
        .Produces<VehicleDetailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPatch("/{vehicleId:guid}/odometer", async (
            Guid vehicleId,
            UpdateVehicleOdometerRequest request,
            ICommandHandler<UpdateVehicleOdometerCommand> handler,
            CancellationToken ct) =>
        {
            var command = new UpdateVehicleOdometerCommand(vehicleId, request.OdometerKm);
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("UpdateVehicleOdometer")
        .WithSummary("Advances the current odometer reading of an active vehicle.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{vehicleId:guid}/archive", async (
            Guid vehicleId,
            SetVehicleArchiveRequest request,
            ICommandHandler<SetVehicleArchiveStatusCommand> handler,
            CancellationToken ct) =>
        {
            var command = new SetVehicleArchiveStatusCommand(vehicleId, request.IsArchived);
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("SetVehicleArchiveStatus")
        .WithSummary("Archives a sold/retired vehicle or restores it back to active status.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{vehicleId:guid}", async (
            Guid vehicleId,
            ICommandHandler<DeleteVehicleCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(new DeleteVehicleCommand(vehicleId), ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("DeleteVehicle")
        .WithSummary("Permanently deletes a vehicle and all associated operational records and attachments.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
