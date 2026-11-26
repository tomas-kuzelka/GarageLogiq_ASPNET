using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Users;

/// <summary>
/// Represents a hashed, rotatable refresh token persisted for a user session.
/// </summary>
public sealed class RefreshToken : Entity<Guid>
{
    private RefreshToken()
    {
    }

    private RefreshToken(
        Guid id,
        Guid userId,
        string tokenHash,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
        : base(id)
    {
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    /// <summary>Gets the owning user identifier.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Gets the SHA-256 hash of the raw refresh token.</summary>
    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>Gets the UTC timestamp when this token was issued.</summary>
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>Gets the UTC timestamp when this token expires.</summary>
    public DateTimeOffset ExpiresAtUtc { get; private set; }

    /// <summary>Gets the UTC timestamp when this token was revoked, if applicable.</summary>
    public DateTimeOffset? RevokedAtUtc { get; private set; }

    /// <summary>Gets the hash of the successor refresh token issued during rotation, if rotated.</summary>
    public string? ReplacedByTokenHash { get; private set; }

    /// <summary>Gets a value indicating whether the token has been explicitly revoked.</summary>
    public bool IsRevoked => RevokedAtUtc.HasValue;

    /// <summary>
    /// Creates a new active <see cref="RefreshToken"/> instance.
    /// </summary>
    /// <param name="userId">The owning user identifier.</param>
    /// <param name="tokenHash">The non-empty SHA-256 hash of the raw token.</param>
    /// <param name="createdAtUtc">The issuance UTC timestamp.</param>
    /// <param name="expiresAtUtc">The expiration UTC timestamp.</param>
    /// <returns>A new <see cref="RefreshToken"/> entity.</returns>
    public static RefreshToken Create(
        Guid userId,
        string tokenHash,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        if (expiresAtUtc <= createdAtUtc)
        {
            throw new ArgumentException("Expiration timestamp must be strictly after creation timestamp.", nameof(expiresAtUtc));
        }

        return new RefreshToken(Guid.CreateVersion7(), userId, tokenHash, createdAtUtc, expiresAtUtc);
    }

    /// <summary>
    /// Determines whether the refresh token is currently active (neither revoked nor expired).
    /// </summary>
    /// <param name="nowUtc">The current UTC timestamp.</param>
    /// <returns><see langword="true"/> if active; otherwise, <see langword="false"/>.</returns>
    public bool IsActive(DateTimeOffset nowUtc) => !IsRevoked && nowUtc < ExpiresAtUtc;

    /// <summary>
    /// Revokes the refresh token and optionally records the hash of its replacement token.
    /// </summary>
    /// <param name="revokedAtUtc">The UTC timestamp of revocation.</param>
    /// <param name="replacedByTokenHash">Optional hash of the rotated replacement token.</param>
    public void Revoke(DateTimeOffset revokedAtUtc, string? replacedByTokenHash = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = revokedAtUtc;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
