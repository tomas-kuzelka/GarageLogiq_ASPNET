using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Auth.Logout;

/// <summary>
/// Command to revoke either a single refresh token or all active refresh tokens of the authenticated user.
/// </summary>
/// <param name="RefreshToken">The specific refresh token to revoke when <paramref name="RevokeAllSessions"/> is <see langword="false"/>.</param>
/// <param name="RevokeAllSessions">When <see langword="true"/>, revokes all active sessions across all devices.</param>
public sealed record LogoutUserCommand(string? RefreshToken, bool RevokeAllSessions = false) : ICommand;

internal sealed class LogoutUserValidator : AbstractValidator<LogoutUserCommand>
{
    public LogoutUserValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty()
            .When(x => !x.RevokeAllSessions)
            .WithMessage("RefreshToken is required unless RevokeAllSessions is true.");

        RuleFor(x => x.RefreshToken).MaximumLength(512);
    }
}

internal sealed class LogoutUserCommandHandler(
    ICurrentUser currentUser,
    IUserRepository userRepository,
    ITokenProvider tokenProvider,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<LogoutUserCommand>
{
    public async Task<Result> HandleAsync(LogoutUserCommand command, CancellationToken cancellationToken = default)
    {
        DateTimeOffset nowUtc = timeProvider.GetUtcNow();

        if (command.RevokeAllSessions)
        {
            await userRepository.RevokeAllActiveRefreshTokensAsync(currentUser.UserId, nowUtc, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        string tokenHash = tokenProvider.ComputeTokenHash(command.RefreshToken!);
        RefreshToken? refreshToken = await userRepository.GetRefreshTokenByHashAsync(tokenHash, cancellationToken);

        if (refreshToken is not null && refreshToken.UserId == currentUser.UserId && !refreshToken.IsRevoked)
        {
            refreshToken.Revoke(nowUtc);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
