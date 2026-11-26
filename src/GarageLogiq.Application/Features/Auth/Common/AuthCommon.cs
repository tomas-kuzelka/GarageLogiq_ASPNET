using FluentValidation;

namespace GarageLogiq.Application.Features.Auth.Common;

/// <summary>
/// Represents an issued pair of JWT access and refresh tokens returned after authentication or token rotation.
/// </summary>
/// <param name="AccessToken">The short-lived JWT bearer token.</param>
/// <param name="AccessTokenExpiresAtUtc">The UTC timestamp when the access token expires.</param>
/// <param name="RefreshToken">The raw refresh token used to rotate the session.</param>
/// <param name="RefreshTokenExpiresAtUtc">The UTC timestamp when the refresh token expires.</param>
public sealed record AuthTokensResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc);

internal static class PasswordValidationExtensions
{
    public static IRuleBuilderOptions<T, string> ApplyStrongPasswordRules<T>(
        this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
}
