using System.ComponentModel.DataAnnotations;
using GarageLogiq.Application.Abstractions.Authentication;
using Microsoft.Extensions.Options;

namespace GarageLogiq.Infrastructure.Configuration;

/// <summary>
/// Strongly-typed configuration options for JWT bearer tokens, token lifetimes, and account security policies.
/// </summary>
public sealed class AuthOptions
{
    /// <summary>Configuration section name in <c>appsettings.json</c> and <c>user-secrets</c>.</summary>
    public const string SectionName = "Auth";

    /// <summary>Gets the symmetric HMAC-SHA256 signing key (at least 32 characters).</summary>
    [Required]
    [MinLength(32)]
    public string JwtSigningKey { get; init; } = string.Empty;

    /// <summary>Gets the expected JWT token issuer (<c>iss</c> claim).</summary>
    [Required]
    public string Issuer { get; init; } = "GarageLogiq.Api";

    /// <summary>Gets the expected JWT token audience (<c>aud</c> claim).</summary>
    [Required]
    public string Audience { get; init; } = "GarageLogiq.Client";

    /// <summary>Gets the access token lifetime in minutes.</summary>
    [Range(1, 1440)]
    public int AccessTokenMinutes { get; init; } = 15;

    /// <summary>Gets the refresh token lifetime in days.</summary>
    [Range(1, 90)]
    public int RefreshTokenDays { get; init; } = 14;

    /// <summary>Gets the email confirmation token lifetime in hours.</summary>
    [Range(1, 168)]
    public int EmailConfirmationHours { get; init; } = 24;

    /// <summary>Gets the password reset token lifetime in minutes.</summary>
    [Range(5, 1440)]
    public int PasswordResetMinutes { get; init; } = 60;

    /// <summary>Gets a value indicating whether email confirmation is required before login.</summary>
    public bool RequireConfirmedEmail { get; init; } = true;
}

internal sealed class AuthPolicySettingsAdapter(IOptions<AuthOptions> options) : IAuthPolicySettings
{
    private readonly AuthOptions _options = options.Value;

    public bool RequireConfirmedEmail => _options.RequireConfirmedEmail;

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(_options.RefreshTokenDays);

    public TimeSpan EmailConfirmationTokenLifetime => TimeSpan.FromHours(_options.EmailConfirmationHours);

    public TimeSpan PasswordResetTokenLifetime => TimeSpan.FromMinutes(_options.PasswordResetMinutes);
}
