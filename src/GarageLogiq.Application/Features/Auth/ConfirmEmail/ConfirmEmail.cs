using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Auth.ConfirmEmail;

/// <summary>
/// Command to verify and activate a user's email address using a single-use token.
/// </summary>
/// <param name="Token">The raw email confirmation token.</param>
public sealed record ConfirmEmailCommand(string Token) : ICommand;

internal sealed class ConfirmEmailValidator : AbstractValidator<ConfirmEmailCommand>
{
    public ConfirmEmailValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
    }
}

internal sealed class ConfirmEmailCommandHandler(
    IUserRepository userRepository,
    ITokenProvider tokenProvider,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ConfirmEmailCommand>
{
    public async Task<Result> HandleAsync(ConfirmEmailCommand command, CancellationToken cancellationToken = default)
    {
        string tokenHash = tokenProvider.ComputeTokenHash(command.Token);
        UserActionToken? actionToken = await userRepository.GetActionTokenByHashAsync(tokenHash, cancellationToken);
        if (actionToken is null)
        {
            return Result.Failure(UserErrors.InvalidOrExpiredToken);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        Result consumeResult = actionToken.Consume(UserTokenPurpose.EmailConfirmation, nowUtc);
        if (consumeResult.IsFailure)
        {
            return consumeResult;
        }

        User? user = await userRepository.GetByIdAsync(actionToken.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.InvalidOrExpiredToken);
        }

        user.ConfirmEmail();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
