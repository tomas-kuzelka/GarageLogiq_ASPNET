using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace GarageLogiq.Api.Infrastructure;

/// <summary>
/// Named authorization policy constants enforced across Minimal API endpoint groups.
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>Policy requiring the <c>Admin</c> user role.</summary>
    public const string AdminOnly = "AdminOnly";
}

/// <summary>
/// Named rate-limiting policy constants protecting public endpoints against abuse and brute-force attacks.
/// </summary>
public static class RateLimitingPolicies
{
    /// <summary>Fixed-window per-IP rate limit applied to public authentication endpoints.</summary>
    public const string AuthEndpoints = "AuthEndpoints";
}

/// <summary>
/// Enriches the generated OpenAPI v1 specification with the <c>Bearer</c> JWT security scheme
/// so interactive clients such as Scalar UI can send authenticated requests.
/// </summary>
internal sealed class BearerSecuritySchemeTransformer(
    IAuthenticationSchemeProvider authenticationSchemeProvider) : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        IEnumerable<AuthenticationScheme> schemes = await authenticationSchemeProvider.GetAllSchemesAsync();
        if (!schemes.Any(s => string.Equals(s.Name, "Bearer", StringComparison.Ordinal)))
        {
            return;
        }

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>(StringComparer.Ordinal);

        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            In = ParameterLocation.Header,
            BearerFormat = "JWT",
            Description = "Enter a valid JWT access token obtained from /api/v1/auth/login."
        };
    }
}
