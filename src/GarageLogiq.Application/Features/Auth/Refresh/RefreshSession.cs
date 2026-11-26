using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Auth.Refresh;

/// <summary>
/// Command to rotate an active refresh token and issue a fresh pair of JWT and refresh tokens.
/// </summary>
/// <param name="RefreshToken">The raw refresh token previously issued to the client.</param>
public sealed record RefreshSessionCommand(string RefreshToken) : ICommand<AuthTokensResponse>;

internal sealed class RefreshSessionValidator : AbstractValidator<RefreshSessionCommand>
{
    public RefreshSessionValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
    }
}

internal sealed class RefreshSessionCommandHandler(
    IUserRepository userRepository,
    ITokenProvider tokenProvider,
    IAuthPolicySettings authPolicy,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RefreshSessionCommand, AuthTokensResponse>
{
    public async Task<Result<AuthTokensResponse>> HandleAsync(
        RefreshSessionCommand command,
        CancellationToken cancellationToken = default)
    {
        string tokenHash = tokenProvider.ComputeTokenHash(command.RefreshToken);
        RefreshToken? existingToken = await userRepository.GetRefreshTokenByHashAsync(tokenHash, cancellationToken);
        if (existingToken is null)
        {
            return Result.Failure<AuthTokensResponse>(UserErrors.InvalidOrExpiredToken);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();

        // Reuse detection: if an already rotated token is replayed, revoke all active sessions for the user.
        if (existingToken.IsRevoked)
        {
            if (existingToken.ReplacedByTokenHash is not null)
            {
                await userRepository.RevokeAllActiveRefreshTokensAsync(existingToken.UserId, nowUtc, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return Result.Failure<AuthTokensResponse>(UserErrors.InvalidOrExpiredToken);
        }

        if (!existingToken.IsActive(nowUtc))
        {
            return Result.Failure<AuthTokensResponse>(UserErrors.InvalidOrExpiredToken);
        }

        User? user = await userRepository.GetByIdAsync(existingToken.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AuthTokensResponse>(UserErrors.InvalidOrExpiredToken);
        }

        Result canSignIn = user.EnsureCanSignIn(authPolicy.RequireConfirmedEmail);
        if (canSignIn.IsFailure)
        {
            return Result.Failure<AuthTokensResponse>(canSignIn.Error);
        }

        AccessTokenResult accessToken = tokenProvider.CreateAccessToken(user);
        GeneratedSecurityToken rotatedSecret = tokenProvider.GenerateSecureToken();
        DateTimeOffset newRefreshExpiresAtUtc = nowUtc.Add(authPolicy.RefreshTokenLifetime);

        existingToken.Revoke(nowUtc, rotatedSecret.TokenHash);
        userRepository.AddRefreshToken(
            RefreshToken.Create(user.Id, rotatedSecret.TokenHash, nowUtc, newRefreshExpiresAtUtc));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new AuthTokensResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            rotatedSecret.RawToken,
            newRefreshExpiresAtUtc));
    }
}
