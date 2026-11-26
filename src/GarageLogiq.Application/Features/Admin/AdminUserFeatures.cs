using FluentValidation;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Features.Admin;

/// <summary>
/// Administrative query to retrieve a paginated and filtered list of registered user accounts.
/// </summary>
/// <param name="Page">The 1-based page number.</param>
/// <param name="PageSize">The number of items per page (1..100).</param>
/// <param name="Search">Optional substring filter applied to email or full name.</param>
/// <param name="IsActive">Optional filter for active/inactive accounts.</param>
public sealed record GetAdminUsersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null) : IQuery<PagedList<UserSummaryResponse>>;

internal sealed class GetAdminUsersValidator : AbstractValidator<GetAdminUsersQuery>
{
    public GetAdminUsersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(120);
    }
}

internal sealed class GetAdminUsersQueryHandler(IUserRepository userRepository)
    : IQueryHandler<GetAdminUsersQuery, PagedList<UserSummaryResponse>>
{
    public async Task<Result<PagedList<UserSummaryResponse>>> HandleAsync(
        GetAdminUsersQuery query,
        CancellationToken cancellationToken = default)
    {
        PagedList<UserSummaryResponse> page = await userRepository.GetUsersPageAsync(
            query.Page,
            query.PageSize,
            query.Search,
            query.IsActive,
            cancellationToken);

        return Result.Success(page);
    }
}

/// <summary>
/// Administrative command to activate or deactivate a user account.
/// </summary>
/// <param name="TargetUserId">The identifier of the user account to update.</param>
/// <param name="IsActive">The target active status.</param>
public sealed record SetUserActiveStatusCommand(Guid TargetUserId, bool IsActive) : ICommand;

internal sealed class SetUserActiveStatusValidator : AbstractValidator<SetUserActiveStatusCommand>
{
    public SetUserActiveStatusValidator()
    {
        RuleFor(x => x.TargetUserId).NotEmpty();
    }
}

internal sealed class SetUserActiveStatusCommandHandler(
    ICurrentUser currentUser,
    IUserRepository userRepository,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<SetUserActiveStatusCommand>
{
    public async Task<Result> HandleAsync(
        SetUserActiveStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        User? targetUser = await userRepository.GetByIdAsync(command.TargetUserId, cancellationToken);
        if (targetUser is null)
        {
            return Result.Failure(UserErrors.NotFound(command.TargetUserId));
        }

        Result statusResult = targetUser.SetActiveStatus(command.IsActive, currentUser.UserId);
        if (statusResult.IsFailure)
        {
            return statusResult;
        }

        if (!command.IsActive)
        {
            await userRepository.RevokeAllActiveRefreshTokensAsync(
                targetUser.Id,
                timeProvider.GetUtcNow(),
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
