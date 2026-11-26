using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Fuelings;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Request payload for creating or updating a fueling or EV charging record on a vehicle.
/// </summary>
/// <param name="FueledAtUtc">The UTC timestamp when fueling took place.</param>
/// <param name="OdometerKm">The odometer reading in whole kilometers.</param>
/// <param name="FuelType">The fuel or energy type dispensed (must match vehicle's primary or secondary fuel).</param>
/// <param name="Quantity">The dispensed quantity in canonical units (L, kg, or kWh).</param>
/// <param name="OriginalAmount">The total payment amount in <paramref name="OriginalCurrency"/>.</param>
/// <param name="OriginalCurrency">Optional ISO 4217 currency code; defaults to the vehicle's base currency.</param>
/// <param name="BaseAmount">Optional settled amount in the vehicle's base currency (required when paying in foreign currency).</param>
/// <param name="IsFullTank">Indicates whether the tank/battery was filled completely.</param>
/// <param name="MissedPreviousFueling">Indicates whether a prior fueling receipt was omitted before this entry.</param>
/// <param name="StationName">Optional station name.</param>
/// <param name="Notes">Optional notes.</param>
public sealed record SaveFuelingRequest(
    DateTimeOffset FueledAtUtc,
    int OdometerKm,
    string FuelType,
    decimal Quantity,
    decimal OriginalAmount,
    string? OriginalCurrency = null,
    decimal? BaseAmount = null,
    bool IsFullTank = true,
    bool MissedPreviousFueling = false,
    string? StationName = null,
    string? Notes = null);

/// <summary>
/// Maps authenticated fueling and EV charging endpoints under <c>/api/v1/vehicles/{vehicleId}/fuelings</c>.
/// </summary>
public sealed class FuelingEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/vehicles/{vehicleId:guid}/fuelings")
            .WithTags("Fuelings")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid vehicleId,
            int? page,
            int? pageSize,
            string? fuelType,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            IQueryHandler<GetFuelingsQuery, PagedList<FuelingResponse>> handler,
            CancellationToken ct) =>
        {
            var query = new GetFuelingsQuery(vehicleId, page ?? 1, pageSize ?? 20, fuelType, fromUtc, toUtc);
            Result<PagedList<FuelingResponse>> result = await handler.HandleAsync(query, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetVehicleFuelings")
        .WithSummary("Returns a paginated history of fueling/charging sessions and calculated consumption.")
        .Produces<PagedList<FuelingResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (
            Guid vehicleId,
            SaveFuelingRequest request,
            ICommandHandler<RecordFuelingCommand, FuelingResponse> handler,
            CancellationToken ct) =>
        {
            var command = new RecordFuelingCommand(
                vehicleId,
                request.FueledAtUtc,
                request.OdometerKm,
                request.FuelType,
                request.Quantity,
                request.OriginalAmount,
                request.OriginalCurrency,
                request.BaseAmount,
                request.IsFullTank,
                request.MissedPreviousFueling,
                request.StationName,
                request.Notes);

            Result<FuelingResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: created => Results.Created(
                    $"/api/v1/vehicles/{vehicleId}/fuelings/{created.Id}",
                    created),
                onFailure: ApiResults.Problem);
        })
        .WithName("RecordFueling")
        .WithSummary("Logs a fueling or charging session (including backdated and foreign-currency entries) and recalculates consumption.")
        .Produces<FuelingResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{fuelingId:guid}", async (
            Guid vehicleId,
            Guid fuelingId,
            IQueryHandler<GetFuelingByIdQuery, FuelingResponse> handler,
            CancellationToken ct) =>
        {
            Result<FuelingResponse> result = await handler.HandleAsync(new GetFuelingByIdQuery(vehicleId, fuelingId), ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetFuelingById")
        .WithSummary("Returns detailed information about a single fueling or charging record.")
        .Produces<FuelingResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{fuelingId:guid}", async (
            Guid vehicleId,
            Guid fuelingId,
            SaveFuelingRequest request,
            ICommandHandler<UpdateFuelingCommand, FuelingResponse> handler,
            CancellationToken ct) =>
        {
            var command = new UpdateFuelingCommand(
                vehicleId,
                fuelingId,
                request.FueledAtUtc,
                request.OdometerKm,
                request.FuelType,
                request.Quantity,
                request.OriginalAmount,
                request.OriginalCurrency,
                request.BaseAmount,
                request.IsFullTank,
                request.MissedPreviousFueling,
                request.StationName,
                request.Notes);

            Result<FuelingResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("UpdateFueling")
        .WithSummary("Updates an existing fueling record and recalculates affected consumption segments and vehicle odometer.")
        .Produces<FuelingResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{fuelingId:guid}", async (
            Guid vehicleId,
            Guid fuelingId,
            ICommandHandler<DeleteFuelingCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(new DeleteFuelingCommand(vehicleId, fuelingId), ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("DeleteFueling")
        .WithSummary("Deletes a fueling record and recalculates downstream consumption and vehicle odometer.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
