using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Admin;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Request payload for activating or deactivating a user account.
/// </summary>
/// <param name="IsActive">The target active status.</param>
public sealed record UpdateUserStatusRequest(bool IsActive);

/// <summary>
/// Maps administrative user-management endpoints under <c>/api/v1/admin/users</c> restricted to the <c>Admin</c> role.
/// </summary>
public sealed class AdminEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/admin/users")
            .WithTags("Admin")
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        group.MapGet("/", async (
            int? page,
            int? pageSize,
            string? search,
            bool? isActive,
            IQueryHandler<GetAdminUsersQuery, PagedList<UserSummaryResponse>> handler,
            CancellationToken ct) =>
        {
            var query = new GetAdminUsersQuery(page ?? 1, pageSize ?? 20, search, isActive);
            Result<PagedList<UserSummaryResponse>> result = await handler.HandleAsync(query, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetAdminUsers")
        .WithSummary("Returns a paginated and filtered list of registered user accounts.")
        .Produces<PagedList<UserSummaryResponse>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPatch("/{userId:guid}/status", async (
            Guid userId,
            UpdateUserStatusRequest request,
            ICommandHandler<SetUserActiveStatusCommand> handler,
            CancellationToken ct) =>
        {
            var command = new SetUserActiveStatusCommand(userId, request.IsActive);
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("SetUserActiveStatus")
        .WithSummary("Activates or deactivates a user account and revokes active sessions upon deactivation.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
