using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Notifications;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Auth.PasswordRecovery;

/// <summary>
/// Command to request a single-use password reset token sent via <see cref="IEmailSender"/>.
/// Always succeeds for syntactically valid emails to prevent account enumeration.
/// </summary>
/// <param name="Email">The email address of the account to recover.</param>
public sealed record ForgotPasswordCommand(string Email) : ICommand;

internal sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(UserErrors.MaxEmailLength).EmailAddress();
    }
}

internal sealed class ForgotPasswordCommandHandler(
    IUserRepository userRepository,
    ITokenProvider tokenProvider,
    IAuthPolicySettings authPolicy,
    IEmailSender emailSender,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ForgotPasswordCommand>
{
    public async Task<Result> HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken = default)
    {
        Result<Email> emailResult = Email.Create(command.Email);
        if (emailResult.IsFailure)
        {
            return Result.Success();
        }

        User? user = await userRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Result.Success();
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        GeneratedSecurityToken generated = tokenProvider.GenerateSecureToken();

        var resetToken = UserActionToken.Create(
            user.Id,
            UserTokenPurpose.PasswordReset,
            generated.TokenHash,
            nowUtc,
            nowUtc.Add(authPolicy.PasswordResetTokenLifetime));

        userRepository.AddActionToken(resetToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await emailSender.SendPasswordResetAsync(
            user.Email.Value,
            user.FullName,
            generated.RawToken,
            cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// Command to set a new password using a valid single-use password reset token.
/// </summary>
/// <param name="Token">The raw password reset token.</param>
/// <param name="NewPassword">The new plaintext password meeting strength requirements.</param>
public sealed record ResetPasswordCommand(string Token, string NewPassword) : ICommand;

internal sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
        RuleFor(x => x.NewPassword).ApplyStrongPasswordRules();
    }
}

internal sealed class ResetPasswordCommandHandler(
    IUserRepository userRepository,
    ITokenProvider tokenProvider,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ResetPasswordCommand>
{
    public async Task<Result> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken = default)
    {
        string tokenHash = tokenProvider.ComputeTokenHash(command.Token);
        UserActionToken? actionToken = await userRepository.GetActionTokenByHashAsync(tokenHash, cancellationToken);
        if (actionToken is null)
        {
            return Result.Failure(UserErrors.InvalidOrExpiredToken);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        Result consumeResult = actionToken.Consume(UserTokenPurpose.PasswordReset, nowUtc);
        if (consumeResult.IsFailure)
        {
            return consumeResult;
        }

        User? user = await userRepository.GetByIdAsync(actionToken.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Result.Failure(UserErrors.InvalidOrExpiredToken);
        }

        user.ChangePassword(passwordHasher.Hash(command.NewPassword));
        user.ConfirmEmail();

        await userRepository.RevokeAllActiveRefreshTokensAsync(user.Id, nowUtc, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
