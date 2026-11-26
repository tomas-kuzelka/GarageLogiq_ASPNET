using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Notifications;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Auth.Register;

/// <summary>
/// Command to register a new user account and trigger email verification.
/// </summary>
/// <param name="Email">The user's email address.</param>
/// <param name="Password">The user's plaintext password.</param>
/// <param name="FullName">The user's display full name.</param>
public sealed record RegisterUserCommand(
    string Email,
    string Password,
    string FullName) : ICommand<RegisterUserResponse>;

/// <summary>
/// Response returned upon successful user registration.
/// </summary>
/// <param name="UserId">The newly created user identifier.</param>
/// <param name="Email">The normalized email address.</param>
/// <param name="EmailConfirmationRequired">Indicates whether email confirmation is required before login.</param>
public sealed record RegisterUserResponse(
    Guid UserId,
    string Email,
    bool EmailConfirmationRequired);

internal sealed class RegisterUserValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(UserErrors.MaxEmailLength).EmailAddress();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(UserErrors.MaxFullNameLength);
        RuleFor(x => x.Password).ApplyStrongPasswordRules();
    }
}

internal sealed class RegisterUserCommandHandler(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    ITokenProvider tokenProvider,
    IAuthPolicySettings authPolicy,
    IEmailSender emailSender,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RegisterUserCommand, RegisterUserResponse>
{
    public async Task<Result<RegisterUserResponse>> HandleAsync(
        RegisterUserCommand command,
        CancellationToken cancellationToken = default)
    {
        Result<Email> emailResult = Email.Create(command.Email);
        if (emailResult.IsFailure)
        {
            return Result.Failure<RegisterUserResponse>(emailResult.Error);
        }

        if (await userRepository.ExistsByEmailAsync(emailResult.Value, cancellationToken))
        {
            return Result.Failure<RegisterUserResponse>(UserErrors.EmailAlreadyInUse);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        string passwordHash = passwordHasher.Hash(command.Password);

        Result<User> userResult = User.Register(
            emailResult.Value,
            passwordHash,
            command.FullName,
            nowUtc,
            UserRole.User,
            emailConfirmed: !authPolicy.RequireConfirmedEmail);

        if (userResult.IsFailure)
        {
            return Result.Failure<RegisterUserResponse>(userResult.Error);
        }

        User user = userResult.Value;
        userRepository.Add(user);

        string? rawConfirmationToken = null;
        if (authPolicy.RequireConfirmedEmail)
        {
            GeneratedSecurityToken generated = tokenProvider.GenerateSecureToken();
            rawConfirmationToken = generated.RawToken;

            var confirmationToken = UserActionToken.Create(
                user.Id,
                UserTokenPurpose.EmailConfirmation,
                generated.TokenHash,
                nowUtc,
                nowUtc.Add(authPolicy.EmailConfirmationTokenLifetime));

            userRepository.AddActionToken(confirmationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (rawConfirmationToken is not null)
        {
            await emailSender.SendEmailConfirmationAsync(
                user.Email.Value,
                user.FullName,
                rawConfirmationToken,
                cancellationToken);
        }

        return Result.Success(new RegisterUserResponse(
            user.Id,
            user.Email.Value,
            authPolicy.RequireConfirmedEmail));
    }
}
