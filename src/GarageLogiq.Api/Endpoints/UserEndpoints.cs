using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Features.Users;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Maps authenticated user profile and password-change endpoints under <c>/api/v1/users</c>.
/// </summary>
public sealed class UserEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/users")
            .WithTags("Users")
            .RequireAuthorization();

        group.MapGet("/me", async (
            IQueryHandler<GetCurrentUserQuery, UserProfileResponse> handler,
            CancellationToken ct) =>
        {
            Result<UserProfileResponse> result = await handler.HandleAsync(new GetCurrentUserQuery(), ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("GetCurrentUser")
        .WithSummary("Returns the profile of the currently authenticated user.")
        .Produces<UserProfileResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPut("/me", async (
            UpdateUserProfileCommand command,
            ICommandHandler<UpdateUserProfileCommand, UserProfileResponse> handler,
            CancellationToken ct) =>
        {
            Result<UserProfileResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("UpdateCurrentUser")
        .WithSummary("Updates the display name of the currently authenticated user.")
        .Produces<UserProfileResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/me/change-password", async (
            ChangeUserPasswordCommand command,
            ICommandHandler<ChangeUserPasswordCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("ChangeCurrentUserPassword")
        .WithSummary("Changes the password of the authenticated user and revokes existing refresh tokens.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}
