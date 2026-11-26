using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Domain.Users;

namespace GarageLogiq.Api.Infrastructure;

/// <summary>
/// Resolves the currently authenticated user's claims from the active <see cref="HttpContext"/>.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    /// <inheritdoc />
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    public Guid UserId
    {
        get
        {
            string? rawId = Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                            ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(rawId, out Guid userId)
                ? userId
                : throw new InvalidOperationException("Authenticated user identifier claim is unavailable.");
        }
    }

    /// <inheritdoc />
    public string Email =>
        Principal?.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? Principal?.FindFirstValue(ClaimTypes.Email)
        ?? string.Empty;

    /// <inheritdoc />
    public UserRole Role
    {
        get
        {
            string? rawRole = Principal?.FindFirstValue(ClaimTypes.Role);
            return Enum.TryParse(rawRole, ignoreCase: true, out UserRole role) ? role : UserRole.User;
        }
    }
}
