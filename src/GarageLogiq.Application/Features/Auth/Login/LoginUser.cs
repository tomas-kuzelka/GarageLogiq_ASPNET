using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Auth.Login;

/// <summary>
/// Command to authenticate a user with email and password and issue JWT + refresh tokens.
/// </summary>
/// <param name="Email">The user's email address.</param>
/// <param name="Password">The user's plaintext password.</param>
public sealed record LoginUserCommand(string Email, string Password) : ICommand<AuthTokensResponse>;

internal sealed class LoginUserValidator : AbstractValidator<LoginUserCommand>
{
    public LoginUserValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(UserErrors.MaxEmailLength).EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

internal sealed class LoginUserCommandHandler(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    ITokenProvider tokenProvider,
    IAuthPolicySettings authPolicy,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<LoginUserCommand, AuthTokensResponse>
{
    public async Task<Result<AuthTokensResponse>> HandleAsync(
        LoginUserCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Email> emailResult = Email.Create(command.Email);
        if (emailResult.IsFailure)
        {
            return Result.Failure<AuthTokensResponse>(UserErrors.InvalidCredentials);
        }

        User? user = await userRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (user is null || !passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            return Result.Failure<AuthTokensResponse>(UserErrors.InvalidCredentials);
        }

        Result canSignIn = user.EnsureCanSignIn(authPolicy.RequireConfirmedEmail);
        if (canSignIn.IsFailure)
        {
            return Result.Failure<AuthTokensResponse>(canSignIn.Error);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        AccessTokenResult accessToken = tokenProvider.CreateAccessToken(user);
        GeneratedSecurityToken refreshSecret = tokenProvider.GenerateSecureToken();
        DateTimeOffset refreshExpiresAtUtc = nowUtc.Add(authPolicy.RefreshTokenLifetime);

        var refreshToken = RefreshToken.Create(user.Id, refreshSecret.TokenHash, nowUtc, refreshExpiresAtUtc);
        userRepository.AddRefreshToken(refreshToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new AuthTokensResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            refreshSecret.RawToken,
            refreshExpiresAtUtc));
    }
}
