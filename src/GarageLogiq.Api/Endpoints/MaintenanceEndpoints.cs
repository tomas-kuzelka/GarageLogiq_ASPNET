using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Maintenance;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Request payload for creating a new maintenance or service record on a vehicle.
/// </summary>
/// <param name="PerformedOn">The calendar date when the maintenance took place.</param>
/// <param name="OdometerKm">The odometer reading in whole kilometers.</param>
/// <param name="Category">The maintenance category.</param>
/// <param name="Title">The short summary title.</param>
/// <param name="OriginalAmount">Optional lump-sum total; required when <paramref name="Items"/> is empty.</param>
/// <param name="OriginalCurrency">Optional ISO 4217 currency code; defaults to vehicle base currency.</param>
/// <param name="BaseAmount">Optional settled amount in the vehicle's base currency (required for foreign currencies).</param>
/// <param name="WorkshopName">Optional workshop or mechanic name.</param>
/// <param name="Notes">Optional detailed notes.</param>
/// <param name="Items">Optional list of itemized parts and labor entries.</param>
/// <param name="CompletedReminderId">Optional identifier of a maintenance reminder fulfilled by this service.</param>
public sealed record CreateMaintenanceRequest(
    DateOnly PerformedOn,
    int OdometerKm,
    string Category,
    string Title,
    decimal? OriginalAmount = null,
    string? OriginalCurrency = null,
    decimal? BaseAmount = null,
    string? WorkshopName = null,
    string? Notes = null,
    IReadOnlyList<MaintenanceItemInput>? Items = null,
    Guid? CompletedReminderId = null);

/// <summary>
/// Request payload for updating an existing maintenance record and replacing its line items.
/// </summary>
/// <param name="PerformedOn">The updated calendar date.</param>
/// <param name="OdometerKm">The updated odometer reading in whole kilometers.</param>
/// <param name="Category">The updated maintenance category.</param>
/// <param name="Title">The updated summary title.</param>
/// <param name="OriginalAmount">Optional updated lump-sum total.</param>
/// <param name="OriginalCurrency">Optional updated ISO 4217 currency code.</param>
/// <param name="BaseAmount">Optional updated base-currency amount.</param>
/// <param name="WorkshopName">Updated optional workshop name.</param>
/// <param name="Notes">Updated optional detailed notes.</param>
/// <param name="Items">Updated optional list of itemized parts and labor entries.</param>
public sealed record UpdateMaintenanceRequest(
    DateOnly PerformedOn,
    int OdometerKm,
    string Category,
    string Title,
    decimal? OriginalAmount = null,
    string? OriginalCurrency = null,
    decimal? BaseAmount = null,
    string? WorkshopName = null,
    string? Notes = null,
    IReadOnlyList<MaintenanceItemInput>? Items = null);

/// <summary>
/// Maps authenticated vehicle maintenance endpoints under <c>/api/v1/vehicles/{vehicleId}/maintenance</c>.
/// </summary>
public sealed class MaintenanceEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/vehicles/{vehicleId:guid}/maintenance")
            .WithTags("Maintenance")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid vehicleId,
            int? page,
            int? pageSize,
            string? category,
            DateOnly? fromDate,
            DateOnly? toDate,
            string? search,
            string? sortBy,
            bool? sortDescending,
            IQueryHandler<GetMaintenanceListQuery, PagedList<MaintenanceSummaryResponse>> handler,
            CancellationToken ct) =>
        {
            var query = new GetMaintenanceListQuery(
                vehicleId,
                page ?? 1,
                pageSize ?? 20,
                category,
                fromDate,
                toDate,
                search,
                sortBy,
                sortDescending ?? true);

            Result<PagedList<MaintenanceSummaryResponse>> result = await handler.HandleAsync(query, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetVehicleMaintenance")
        .WithSummary("Returns a paginated, filtered, and sorted history of maintenance records for a vehicle.")
        .Produces<PagedList<MaintenanceSummaryResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (
            Guid vehicleId,
            CreateMaintenanceRequest request,
            ICommandHandler<RecordMaintenanceCommand, MaintenanceDetailResponse> handler,
            CancellationToken ct) =>
        {
            var command = new RecordMaintenanceCommand(
                vehicleId,
                request.PerformedOn,
                request.OdometerKm,
                request.Category,
                request.Title,
                request.OriginalAmount,
                request.OriginalCurrency,
                request.BaseAmount,
                request.WorkshopName,
                request.Notes,
                request.Items,
                request.CompletedReminderId);

            Result<MaintenanceDetailResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: created => Results.Created(
                    $"/api/v1/vehicles/{vehicleId}/maintenance/{created.Id}",
                    created),
                onFailure: ApiResults.Problem);
        })
        .WithName("RecordMaintenance")
        .WithSummary("Records a new maintenance event (lump-sum or itemized, domestic or foreign currency) and advances vehicle odometer.")
        .Produces<MaintenanceDetailResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{recordId:guid}", async (
            Guid vehicleId,
            Guid recordId,
            IQueryHandler<GetMaintenanceByIdQuery, MaintenanceDetailResponse> handler,
            CancellationToken ct) =>
        {
            Result<MaintenanceDetailResponse> result = await handler.HandleAsync(
                new GetMaintenanceByIdQuery(vehicleId, recordId),
                ct);

            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetMaintenanceById")
        .WithSummary("Returns detailed information including all itemized parts and labor entries for a single maintenance record.")
        .Produces<MaintenanceDetailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{recordId:guid}", async (
            Guid vehicleId,
            Guid recordId,
            UpdateMaintenanceRequest request,
            ICommandHandler<UpdateMaintenanceCommand, MaintenanceDetailResponse> handler,
            CancellationToken ct) =>
        {
            var command = new UpdateMaintenanceCommand(
                vehicleId,
                recordId,
                request.PerformedOn,
                request.OdometerKm,
                request.Category,
                request.Title,
                request.OriginalAmount,
                request.OriginalCurrency,
                request.BaseAmount,
                request.WorkshopName,
                request.Notes,
                request.Items);

            Result<MaintenanceDetailResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("UpdateMaintenance")
        .WithSummary("Updates a maintenance record, atomically replaces its line items, and synchronizes vehicle odometer.")
        .Produces<MaintenanceDetailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{recordId:guid}", async (
            Guid vehicleId,
            Guid recordId,
            ICommandHandler<DeleteMaintenanceCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(new DeleteMaintenanceCommand(vehicleId, recordId), ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("DeleteMaintenance")
        .WithSummary("Permanently deletes a maintenance record and its line items and synchronizes vehicle odometer.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
