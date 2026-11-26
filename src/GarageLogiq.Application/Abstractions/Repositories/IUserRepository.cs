using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Abstractions.Repositories;

/// <summary>
/// Read-model projection representing a user account summary for administrative listings.
/// </summary>
/// <param name="Id">The user's unique identifier.</param>
/// <param name="Email">The user's email address.</param>
/// <param name="FullName">The user's display name.</param>
/// <param name="Role">The user's assigned role name.</param>
/// <param name="EmailConfirmed">Whether the email address is confirmed.</param>
/// <param name="IsActive">Whether the account is active.</param>
/// <param name="CreatedAtUtc">The UTC registration timestamp.</param>
public sealed record UserSummaryResponse(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    bool EmailConfirmed,
    bool IsActive,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Repository abstraction for persisting and querying <see cref="User"/> aggregates and their security tokens.
/// </summary>
public interface IUserRepository
{
    /// <summary>Retrieves a tracked user aggregate by its unique identifier.</summary>
    /// <param name="userId">The user identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The matching <see cref="User"/> or <see langword="null"/>.</returns>
    Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Retrieves a tracked user aggregate by its normalized email address.</summary>
    /// <param name="email">The validated email value object.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The matching <see cref="User"/> or <see langword="null"/>.</returns>
    Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default);

    /// <summary>Checks whether a user account with the specified email already exists.</summary>
    /// <param name="email">The validated email value object.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns><see langword="true"/> if the email is already registered; otherwise, <see langword="false"/>.</returns>
    Task<bool> ExistsByEmailAsync(Email email, CancellationToken cancellationToken = default);

    /// <summary>Marks a new user aggregate for insertion.</summary>
    /// <param name="user">The user aggregate to add.</param>
    void Add(User user);

    /// <summary>Marks a new refresh token for insertion.</summary>
    /// <param name="refreshToken">The refresh token entity.</param>
    void AddRefreshToken(RefreshToken refreshToken);

    /// <summary>Retrieves a tracked refresh token by its SHA-256 hash.</summary>
    /// <param name="tokenHash">The SHA-256 token hash.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The matching <see cref="RefreshToken"/> or <see langword="null"/>.</returns>
    Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>Revokes all currently active refresh tokens belonging to the specified user.</summary>
    /// <param name="userId">The target user identifier.</param>
    /// <param name="revokedAtUtc">The UTC timestamp to record for revocation.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task RevokeAllActiveRefreshTokensAsync(
        Guid userId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a new single-use user action token for insertion.</summary>
    /// <param name="actionToken">The action token entity.</param>
    void AddActionToken(UserActionToken actionToken);

    /// <summary>Retrieves a tracked user action token by its SHA-256 hash.</summary>
    /// <param name="tokenHash">The SHA-256 token hash.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The matching <see cref="UserActionToken"/> or <see langword="null"/>.</returns>
    Task<UserActionToken?> GetActionTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>Projects a paginated list of user summaries for administrative views.</summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="searchTerm">Optional email or name substring filter.</param>
    /// <param name="isActive">Optional active-status filter.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A paginated list of <see cref="UserSummaryResponse"/> items.</returns>
    Task<PagedList<UserSummaryResponse>> GetUsersPageAsync(
        int page,
        int pageSize,
        string? searchTerm,
        bool? isActive,
        CancellationToken cancellationToken = default);
}
