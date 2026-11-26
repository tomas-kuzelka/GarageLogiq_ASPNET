using GarageLogiq.Domain.Users;

namespace GarageLogiq.Application.Abstractions.Authentication;

/// <summary>
/// Provides strongly-typed access to the authenticated caller's identity and role claims.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Gets a value indicating whether the current request is authenticated.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Gets the identifier of the authenticated user.</summary>
    Guid UserId { get; }

    /// <summary>Gets the normalized email address of the authenticated user.</summary>
    string Email { get; }

    /// <summary>Gets the authorization role of the authenticated user.</summary>
    UserRole Role { get; }
}

/// <summary>
/// Provides cryptographic password hashing and constant-time verification.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Computes a salted cryptographic hash for the specified plaintext password.</summary>
    /// <param name="password">The plaintext password to hash.</param>
    /// <returns>The formatted salted password hash string.</returns>
    string Hash(string password);

    /// <summary>Verifies a plaintext password against a stored password hash in constant time.</summary>
    /// <param name="password">The candidate plaintext password.</param>
    /// <param name="passwordHash">The stored salted password hash.</param>
    /// <returns><see langword="true"/> if the password matches; otherwise, <see langword="false"/>.</returns>
    bool Verify(string password, string passwordHash);
}

/// <summary>
/// Represents a newly issued JWT access token and its expiration timestamp.
/// </summary>
/// <param name="Token">The serialized JWT bearer token.</param>
/// <param name="ExpiresAtUtc">The UTC expiration timestamp of the access token.</param>
public sealed record AccessTokenResult(string Token, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Represents a newly generated high-entropy security token along with its SHA-256 hash for database storage.
/// </summary>
/// <param name="RawToken">The URL-safe raw token sent to the client or email recipient.</param>
/// <param name="TokenHash">The hex-encoded SHA-256 hash stored in the database.</param>
public sealed record GeneratedSecurityToken(string RawToken, string TokenHash);

/// <summary>
/// Generates JWT access tokens and high-entropy hashed security tokens.
/// </summary>
public interface ITokenProvider
{
    /// <summary>Creates a signed JWT access token for the specified user.</summary>
    /// <param name="user">The authenticated user aggregate.</param>
    /// <returns>An <see cref="AccessTokenResult"/> containing the token and expiration.</returns>
    AccessTokenResult CreateAccessToken(User user);

    /// <summary>Generates a cryptographically random URL-safe token and its SHA-256 hash.</summary>
    /// <returns>A <see cref="GeneratedSecurityToken"/> pair.</returns>
    GeneratedSecurityToken GenerateSecureToken();

    /// <summary>Computes the deterministic SHA-256 hash of a raw security token.</summary>
    /// <param name="rawToken">The raw token supplied by a client.</param>
    /// <returns>The uppercase hex-encoded SHA-256 hash.</returns>
    string ComputeTokenHash(string rawToken);
}

/// <summary>
/// Exposes authentication policy lifetimes and flags to application use-cases.
/// </summary>
public interface IAuthPolicySettings
{
    /// <summary>Gets a value indicating whether users must confirm their email before signing in.</summary>
    bool RequireConfirmedEmail { get; }

    /// <summary>Gets the validity duration of issued refresh tokens.</summary>
    TimeSpan RefreshTokenLifetime { get; }

    /// <summary>Gets the validity duration of email confirmation tokens.</summary>
    TimeSpan EmailConfirmationTokenLifetime { get; }

    /// <summary>Gets the validity duration of password reset tokens.</summary>
    TimeSpan PasswordResetTokenLifetime { get; }
}
