using GarageLogiq.Api.Infrastructure;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.ConfirmEmail;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Auth.Logout;
using GarageLogiq.Application.Features.Auth.PasswordRecovery;
using GarageLogiq.Application.Features.Auth.Refresh;
using GarageLogiq.Application.Features.Auth.Register;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Maps public and session-management authentication endpoints under <c>/api/v1/auth</c>.
/// </summary>
public sealed class AuthEndpoints : IEndpointGroup
{
    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/auth")
            .WithTags("Authentication")
            .RequireRateLimiting(RateLimitingPolicies.AuthEndpoints);

        group.MapPost("/register", async (
            RegisterUserCommand command,
            ICommandHandler<RegisterUserCommand, RegisterUserResponse> handler,
            CancellationToken ct) =>
        {
            Result<RegisterUserResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: value => Results.Created("/api/v1/users/me", value),
                onFailure: ApiResults.Problem);
        })
        .WithName("RegisterUser")
        .WithSummary("Registers a new user account and dispatches an email verification token.")
        .Produces<RegisterUserResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/confirm-email", async (
            ConfirmEmailCommand command,
            ICommandHandler<ConfirmEmailCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("ConfirmEmail")
        .WithSummary("Confirms a user's email address using a single-use verification token.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/login", async (
            LoginUserCommand command,
            ICommandHandler<LoginUserCommand, AuthTokensResponse> handler,
            CancellationToken ct) =>
        {
            Result<AuthTokensResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("LoginUser")
        .WithSummary("Authenticates a user and issues a JWT access token and rotatable refresh token.")
        .Produces<AuthTokensResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/refresh", async (
            RefreshSessionCommand command,
            ICommandHandler<RefreshSessionCommand, AuthTokensResponse> handler,
            CancellationToken ct) =>
        {
            Result<AuthTokensResponse> result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.Ok,
                onFailure: ApiResults.Problem);
        })
        .WithName("RefreshSession")
        .WithSummary("Rotates an active refresh token and returns a new pair of authentication tokens.")
        .Produces<AuthTokensResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/logout", async (
            LogoutUserCommand command,
            ICommandHandler<LogoutUserCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .RequireAuthorization()
        .WithName("LogoutUser")
        .WithSummary("Revokes the specified refresh token or all active sessions of the current user.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/forgot-password", async (
            ForgotPasswordCommand command,
            ICommandHandler<ForgotPasswordCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("ForgotPassword")
        .WithSummary("Issues a password reset token via email if an active account exists.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/reset-password", async (
            ResetPasswordCommand command,
            ICommandHandler<ResetPasswordCommand> handler,
            CancellationToken ct) =>
        {
            Result result = await handler.HandleAsync(command, ct);
            return result.Match(
                onSuccess: Results.NoContent,
                onFailure: ApiResults.Problem);
        })
        .WithName("ResetPassword")
        .WithSummary("Resets the account password using a valid single-use reset token and revokes active sessions.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}
