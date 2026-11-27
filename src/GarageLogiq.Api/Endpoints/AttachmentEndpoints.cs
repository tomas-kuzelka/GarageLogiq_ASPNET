using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Features.Attachments;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Maps authenticated multipart upload, listing, download, and deletion endpoints for binary attachments
/// under <c>/api/v1/vehicles/{vehicleId}</c>.
/// </summary>
public sealed class AttachmentEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/vehicles/{vehicleId:guid}")
            .WithTags("Attachments")
            .RequireAuthorization();

        group.MapGet("/maintenance/{recordId:guid}/attachments", async (
            Guid vehicleId,
            Guid recordId,
            IQueryHandler<GetMaintenanceAttachmentsQuery, IReadOnlyList<AttachmentResponse>> handler,
            CancellationToken ct) =>
        {
            Result<IReadOnlyList<AttachmentResponse>> result = await handler.HandleAsync(
                new GetMaintenanceAttachmentsQuery(vehicleId, recordId),
                ct);

            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetMaintenanceAttachments")
        .WithSummary("Lists metadata of all attachments uploaded for a specific maintenance record.")
        .Produces<IReadOnlyList<AttachmentResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/maintenance/{recordId:guid}/attachments", async (
            Guid vehicleId,
            Guid recordId,
            IFormFile file,
            ICommandHandler<UploadMaintenanceAttachmentCommand, AttachmentResponse> handler,
            CancellationToken ct) =>
        {
            await using Stream stream = file.OpenReadStream();
            var command = new UploadMaintenanceAttachmentCommand(
                vehicleId,
                recordId,
                file.FileName,
                file.Length,
                stream);

            Result<AttachmentResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: created => Results.Created(
                    $"/api/v1/vehicles/{vehicleId}/attachments/{created.Id}",
                    created),
                onFailure: ApiResults.Problem);
        })
        .DisableAntiforgery()
        .WithName("UploadMaintenanceAttachment")
        .WithSummary("Uploads a verified PDF invoice or image attachment to a maintenance record.")
        .Produces<AttachmentResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/fuelings/{fuelingId:guid}/attachments", async (
            Guid vehicleId,
            Guid fuelingId,
            IQueryHandler<GetFuelingAttachmentsQuery, IReadOnlyList<AttachmentResponse>> handler,
            CancellationToken ct) =>
        {
            Result<IReadOnlyList<AttachmentResponse>> result = await handler.HandleAsync(
                new GetFuelingAttachmentsQuery(vehicleId, fuelingId),
                ct);

            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetFuelingAttachments")
        .WithSummary("Lists metadata of all attachments uploaded for a specific fueling record.")
        .Produces<IReadOnlyList<AttachmentResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/fuelings/{fuelingId:guid}/attachments", async (
            Guid vehicleId,
            Guid fuelingId,
            IFormFile file,
            ICommandHandler<UploadFuelingAttachmentCommand, AttachmentResponse> handler,
            CancellationToken ct) =>
        {
            await using Stream stream = file.OpenReadStream();
            var command = new UploadFuelingAttachmentCommand(
                vehicleId,
                fuelingId,
                file.FileName,
                file.Length,
                stream);

            Result<AttachmentResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: created => Results.Created(
                    $"/api/v1/vehicles/{vehicleId}/attachments/{created.Id}",
                    created),
                onFailure: ApiResults.Problem);
        })
        .DisableAntiforgery()
        .WithName("UploadFuelingAttachment")
        .WithSummary("Uploads a verified receipt photo or PDF attachment to a fueling record.")
        .Produces<AttachmentResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/attachments/{attachmentId:guid}", async (
            Guid vehicleId,
            Guid attachmentId,
            HttpContext httpContext,
            IQueryHandler<DownloadAttachmentQuery, AttachmentDownloadResponse> handler,
            CancellationToken ct) =>
        {
            Result<AttachmentDownloadResponse> result = await handler.HandleAsync(
                new DownloadAttachmentQuery(vehicleId, attachmentId),
                ct);

            return result.Match(
                onSuccess: download =>
                {
                    httpContext.Response.Headers.XContentTypeOptions = "nosniff";
                    return Results.File(download.Content, download.ContentType, download.OriginalFileName);
                },
                onFailure: ApiResults.Problem);
        })
        .WithName("DownloadAttachment")
        .WithSummary("Streams a stored attachment file after verifying caller read access to the vehicle.")
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/attachments/{attachmentId:guid}", async (
            Guid vehicleId,
            Guid attachmentId,
            ICommandHandler<DeleteAttachmentCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(new DeleteAttachmentCommand(vehicleId, attachmentId), ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("DeleteAttachment")
        .WithSummary("Deletes an attachment metadata record and removes its physical file from storage.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
