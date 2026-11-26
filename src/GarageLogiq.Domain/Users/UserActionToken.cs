using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Users;

/// <summary>
/// Represents a single-use, time-limited hashed security token for email confirmation or password reset.
/// </summary>
public sealed class UserActionToken : Entity<Guid>
{
    private UserActionToken()
    {
    }

    private UserActionToken(
        Guid id,
        Guid userId,
        UserTokenPurpose purpose,
        string tokenHash,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
        : base(id)
    {
        UserId = userId;
        Purpose = purpose;
        TokenHash = tokenHash;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    /// <summary>Gets the identifier of the user for whom the token was generated.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Gets the security purpose of the token.</summary>
    public UserTokenPurpose Purpose { get; private set; }

    /// <summary>Gets the SHA-256 hash of the raw single-use token.</summary>
    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>Gets the UTC timestamp when the token was issued.</summary>
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>Gets the UTC timestamp when the token expires.</summary>
    public DateTimeOffset ExpiresAtUtc { get; private set; }

    /// <summary>Gets the UTC timestamp when the token was consumed, or <see langword="null"/> if unused.</summary>
    public DateTimeOffset? ConsumedAtUtc { get; private set; }

    /// <summary>
    /// Creates a new single-use <see cref="UserActionToken"/>.
    /// </summary>
    /// <param name="userId">The target user identifier.</param>
    /// <param name="purpose">The security purpose of the token.</param>
    /// <param name="tokenHash">The SHA-256 hash of the raw token.</param>
    /// <param name="createdAtUtc">The issuance UTC timestamp.</param>
    /// <param name="expiresAtUtc">The expiration UTC timestamp.</param>
    /// <returns>A new <see cref="UserActionToken"/> entity.</returns>
    public static UserActionToken Create(
        Guid userId,
        UserTokenPurpose purpose,
        string tokenHash,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        if (expiresAtUtc <= createdAtUtc)
        {
            throw new ArgumentException("Expiration timestamp must be strictly after creation timestamp.", nameof(expiresAtUtc));
        }

        return new UserActionToken(Guid.CreateVersion7(), userId, purpose, tokenHash, createdAtUtc, expiresAtUtc);
    }

    /// <summary>
    /// Determines whether this token matches the expected purpose, has not been consumed, and has not expired.
    /// </summary>
    /// <param name="expectedPurpose">The required token purpose.</param>
    /// <param name="nowUtc">The current UTC timestamp.</param>
    /// <returns><see langword="true"/> if valid; otherwise, <see langword="false"/>.</returns>
    public bool IsValid(UserTokenPurpose expectedPurpose, DateTimeOffset nowUtc) =>
        Purpose == expectedPurpose && !ConsumedAtUtc.HasValue && nowUtc < ExpiresAtUtc;

    /// <summary>
    /// Marks the token as consumed so it cannot be reused.
    /// </summary>
    /// <param name="consumedAtUtc">The UTC timestamp when the token was consumed.</param>
    /// <param name="expectedPurpose">The expected purpose to validate before consumption.</param>
    /// <returns>A <see cref="Result"/> indicating whether consumption succeeded.</returns>
    public Result Consume(UserTokenPurpose expectedPurpose, DateTimeOffset consumedAtUtc)
    {
        if (!IsValid(expectedPurpose, consumedAtUtc))
        {
            return Result.Failure(UserErrors.InvalidOrExpiredToken);
        }

        ConsumedAtUtc = consumedAtUtc;
        return Result.Success();
    }
}
