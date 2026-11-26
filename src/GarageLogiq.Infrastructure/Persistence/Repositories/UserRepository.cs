using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(ApplicationDbContext dbContext) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<User?> GetByEmailAsync(Domain.Users.Email email, CancellationToken cancellationToken = default) =>
        dbContext.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public Task<bool> ExistsByEmailAsync(Domain.Users.Email email, CancellationToken cancellationToken = default) =>
        dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken);

    public void Add(User user) => dbContext.Users.Add(user);

    public void AddRefreshToken(RefreshToken refreshToken) => dbContext.RefreshTokens.Add(refreshToken);

    public Task<RefreshToken?> GetRefreshTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default) =>
        dbContext.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task RevokeAllActiveRefreshTokensAsync(
        Guid userId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        List<RefreshToken> activeTokens = await dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null && t.ExpiresAtUtc > revokedAtUtc)
            .ToListAsync(cancellationToken);

        foreach (RefreshToken token in activeTokens)
        {
            token.Revoke(revokedAtUtc);
        }
    }

    public void AddActionToken(UserActionToken actionToken) => dbContext.UserActionTokens.Add(actionToken);

    public Task<UserActionToken?> GetActionTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default) =>
        dbContext.UserActionTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task<PagedList<UserSummaryResponse>> GetUsersPageAsync(
        int page,
        int pageSize,
        string? searchTerm,
        bool? isActive,
        CancellationToken cancellationToken = default)
    {
        IQueryable<User> query = dbContext.Users.AsNoTracking();

        if (isActive.HasValue)
        {
            query = query.Where(u => u.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string pattern = $"%{searchTerm.Trim()}%";
            query = query.Where(u =>
                EF.Functions.ILike(u.Email, pattern) ||
                EF.Functions.ILike(u.FullName, pattern));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        List<UserSummaryResponse> items = await query
            .OrderByDescending(u => u.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new UserSummaryResponse(
                u.Id,
                u.Email.Value,
                u.FullName,
                u.Role.ToString(),
                u.EmailConfirmed,
                u.IsActive,
                u.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedList<UserSummaryResponse>(items, page, pageSize, totalCount);
    }
}
