using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Users;

/// <summary>
/// Read-model representation of the authenticated user's profile.
/// </summary>
/// <param name="Id">The user's unique identifier.</param>
/// <param name="Email">The user's normalized email address.</param>
/// <param name="FullName">The user's display name.</param>
/// <param name="Role">The user's assigned authorization role.</param>
/// <param name="EmailConfirmed">Indicates whether the email address has been confirmed.</param>
/// <param name="CreatedAtUtc">The UTC registration timestamp.</param>
public sealed record UserProfileResponse(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    bool EmailConfirmed,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Query to retrieve the currently authenticated user's profile.
/// </summary>
public sealed record GetCurrentUserQuery : IQuery<UserProfileResponse>;

internal sealed class GetCurrentUserQueryHandler(
    ICurrentUser currentUser,
    IUserRepository userRepository) : IQueryHandler<GetCurrentUserQuery, UserProfileResponse>
{
    public async Task<Result<UserProfileResponse>> HandleAsync(
        GetCurrentUserQuery query,
        CancellationToken cancellationToken = default)
    {
        User? user = await userRepository.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<UserProfileResponse>(UserErrors.NotFound(currentUser.UserId));
        }

        return Result.Success(new UserProfileResponse(
            user.Id,
            user.Email.Value,
            user.FullName,
            user.Role.ToString(),
            user.EmailConfirmed,
            user.CreatedAtUtc));
    }
}

/// <summary>
/// Command to update the display name of the authenticated user.
/// </summary>
/// <param name="FullName">The new full name.</param>
public sealed record UpdateUserProfileCommand(string FullName) : ICommand<UserProfileResponse>;

internal sealed class UpdateUserProfileValidator : AbstractValidator<UpdateUserProfileCommand>
{
    public UpdateUserProfileValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(UserErrors.MaxFullNameLength);
    }
}

internal sealed class UpdateUserProfileCommandHandler(
    ICurrentUser currentUser,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateUserProfileCommand, UserProfileResponse>
{
    public async Task<Result<UserProfileResponse>> HandleAsync(
        UpdateUserProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        User? user = await userRepository.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<UserProfileResponse>(UserErrors.NotFound(currentUser.UserId));
        }

        Result updateResult = user.UpdateProfile(command.FullName);
        if (updateResult.IsFailure)
        {
            return Result.Failure<UserProfileResponse>(updateResult.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new UserProfileResponse(
            user.Id,
            user.Email.Value,
            user.FullName,
            user.Role.ToString(),
            user.EmailConfirmed,
            user.CreatedAtUtc));
    }
}

/// <summary>
/// Command for an authenticated user to change their password after verifying the current password.
/// </summary>
/// <param name="CurrentPassword">The user's existing plaintext password.</param>
/// <param name="NewPassword">The desired new plaintext password.</param>
public sealed record ChangeUserPasswordCommand(string CurrentPassword, string NewPassword) : ICommand;

internal sealed class ChangeUserPasswordValidator : AbstractValidator<ChangeUserPasswordCommand>
{
    public ChangeUserPasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).ApplyStrongPasswordRules();
    }
}

internal sealed class ChangeUserPasswordCommandHandler(
    ICurrentUser currentUser,
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangeUserPasswordCommand>
{
    public async Task<Result> HandleAsync(
        ChangeUserPasswordCommand command,
        CancellationToken cancellationToken = default)
    {
        User? user = await userRepository.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(currentUser.UserId));
        }

        if (!passwordHasher.Verify(command.CurrentPassword, user.PasswordHash))
        {
            return Result.Failure(UserErrors.InvalidCurrentPassword);
        }

        user.ChangePassword(passwordHasher.Hash(command.NewPassword));
        await userRepository.RevokeAllActiveRefreshTokensAsync(user.Id, timeProvider.GetUtcNow(), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
