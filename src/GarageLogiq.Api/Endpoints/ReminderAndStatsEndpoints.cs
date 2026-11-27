using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Features.Reminders;
using GarageLogiq.Application.Features.Stats;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Request payload for creating or updating a one-time or recurring maintenance reminder.
/// </summary>
/// <param name="Title">The short description of the scheduled service.</param>
/// <param name="Category">The maintenance category.</param>
/// <param name="DueAtOdometerKm">Optional target odometer reading in kilometers.</param>
/// <param name="DueOnDate">Optional target calendar date.</param>
/// <param name="IntervalKilometers">Optional recurring mileage interval in kilometers.</param>
/// <param name="IntervalMonths">Optional recurring calendar interval in months.</param>
/// <param name="Notes">Optional notes.</param>
public sealed record SaveReminderRequest(
    string Title,
    string Category,
    int? DueAtOdometerKm = null,
    DateOnly? DueOnDate = null,
    int? IntervalKilometers = null,
    int? IntervalMonths = null,
    string? Notes = null);

/// <summary>
/// Optional request payload when manually completing a maintenance reminder.
/// </summary>
/// <param name="CompletedOnDate">Optional completion date; defaults to today UTC.</param>
/// <param name="CompletedAtOdometerKm">Optional completion odometer reading; defaults to the vehicle's current odometer.</param>
public sealed record CompleteReminderRequest(
    DateOnly? CompletedOnDate = null,
    int? CompletedAtOdometerKm = null);

/// <summary>
/// Maps authenticated maintenance reminder endpoints under <c>/api/v1/vehicles/{vehicleId}/reminders</c>.
/// </summary>
public sealed class ReminderEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/vehicles/{vehicleId:guid}/reminders")
            .WithTags("Reminders")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid vehicleId,
            bool? includeCompleted,
            string? status,
            IQueryHandler<GetRemindersQuery, IReadOnlyList<ReminderResponse>> handler,
            CancellationToken ct) =>
        {
            var query = new GetRemindersQuery(vehicleId, includeCompleted ?? false, status);
            Result<IReadOnlyList<ReminderResponse>> result = await handler.HandleAsync(query, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetVehicleReminders")
        .WithSummary("Returns maintenance reminders evaluated against current odometer and date, ordered by urgency.")
        .Produces<IReadOnlyList<ReminderResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (
            Guid vehicleId,
            SaveReminderRequest request,
            ICommandHandler<CreateReminderCommand, ReminderResponse> handler,
            CancellationToken ct) =>
        {
            var command = new CreateReminderCommand(
                vehicleId,
                request.Title,
                request.Category,
                request.DueAtOdometerKm,
                request.DueOnDate,
                request.IntervalKilometers,
                request.IntervalMonths,
                request.Notes);

            Result<ReminderResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: created => Results.Created(
                    $"/api/v1/vehicles/{vehicleId}/reminders/{created.Id}",
                    created),
                onFailure: ApiResults.Problem);
        })
        .WithName("CreateReminder")
        .WithSummary("Schedules a new one-time or recurring maintenance reminder by mileage and/or calendar date.")
        .Produces<ReminderResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPut("/{reminderId:guid}", async (
            Guid vehicleId,
            Guid reminderId,
            SaveReminderRequest request,
            ICommandHandler<UpdateReminderCommand, ReminderResponse> handler,
            CancellationToken ct) =>
        {
            var command = new UpdateReminderCommand(
                vehicleId,
                reminderId,
                request.Title,
                request.Category,
                request.DueAtOdometerKm,
                request.DueOnDate,
                request.IntervalKilometers,
                request.IntervalMonths,
                request.Notes);

            Result<ReminderResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("UpdateReminder")
        .WithSummary("Updates an active maintenance reminder.")
        .Produces<ReminderResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{reminderId:guid}", async (
            Guid vehicleId,
            Guid reminderId,
            ICommandHandler<DeleteReminderCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(new DeleteReminderCommand(vehicleId, reminderId), ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("DeleteReminder")
        .WithSummary("Deletes a maintenance reminder.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{reminderId:guid}/complete", async (
            Guid vehicleId,
            Guid reminderId,
            CompleteReminderRequest? request,
            ICommandHandler<CompleteReminderCommand, CompleteReminderResponse> handler,
            CancellationToken ct) =>
        {
            var command = new CompleteReminderCommand(
                vehicleId,
                reminderId,
                request?.CompletedOnDate,
                request?.CompletedAtOdometerKm);

            Result<CompleteReminderResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("CompleteReminder")
        .WithSummary("Marks a reminder as completed and automatically generates the next cycle if recurring.")
        .Produces<CompleteReminderResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}

/// <summary>
/// Maps authenticated operating cost and consumption analytics endpoints under <c>/api/v1/vehicles/{vehicleId}/stats</c>.
/// </summary>
public sealed class VehicleStatsEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/vehicles/{vehicleId:guid}/stats", async (
            Guid vehicleId,
            IQueryHandler<GetVehicleStatsQuery, VehicleStatsResponse> handler,
            CancellationToken ct) =>
        {
            Result<VehicleStatsResponse> result = await handler.HandleAsync(new GetVehicleStatsQuery(vehicleId), ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .RequireAuthorization()
        .WithTags("Statistics")
        .WithName("GetVehicleStats")
        .WithSummary("Computes Total Cost of Ownership (TCO), cost per km, fuel consumption by type, category shares, and yearly breakdowns.")
        .Produces<VehicleStatsResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
