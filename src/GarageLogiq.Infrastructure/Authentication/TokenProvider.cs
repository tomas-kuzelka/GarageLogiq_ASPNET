using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Domain.Users;
using GarageLogiq.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GarageLogiq.Infrastructure.Authentication;

/// <summary>
/// Generates signed JWT bearer access tokens and cryptographically random SHA-256-hashed security tokens.
/// </summary>
public sealed class TokenProvider(
    IOptions<AuthOptions> authOptions,
    TimeProvider timeProvider) : ITokenProvider
{
    private const int SecureTokenByteLength = 32;
    private readonly AuthOptions _options = authOptions.Value;

    /// <inheritdoc />
    public AccessTokenResult CreateAccessToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        DateTimeOffset expiresAtUtc = nowUtc.AddMinutes(_options.AccessTokenMinutes);

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.JwtSigningKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email.Value),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            ]),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            NotBefore = nowUtc.UtcDateTime,
            IssuedAt = nowUtc.UtcDateTime,
            Expires = expiresAtUtc.UtcDateTime,
            SigningCredentials = credentials
        };

        var handler = new JsonWebTokenHandler();
        string token = handler.CreateToken(descriptor);

        return new AccessTokenResult(token, expiresAtUtc);
    }

    /// <inheritdoc />
    public GeneratedSecurityToken GenerateSecureToken()
    {
        Span<byte> randomBytes = stackalloc byte[SecureTokenByteLength];
        RandomNumberGenerator.Fill(randomBytes);

        string rawToken = Base64Url.EncodeToString(randomBytes);
        string tokenHash = ComputeTokenHash(rawToken);

        return new GeneratedSecurityToken(rawToken, tokenHash);
    }

    /// <inheritdoc />
    public string ComputeTokenHash(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);

        byte[] utf8Bytes = Encoding.UTF8.GetBytes(rawToken.Trim());
        byte[] hashBytes = SHA256.HashData(utf8Bytes);

        return Convert.ToHexString(hashBytes);
    }
}
