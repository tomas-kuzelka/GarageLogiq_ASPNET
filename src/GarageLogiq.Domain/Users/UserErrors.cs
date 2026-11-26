using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Users;

/// <summary>
/// Catalog of structured domain errors related to user accounts and authentication flows.
/// </summary>
public static class UserErrors
{
    /// <summary> maximum allowed length for a user's full name. </summary>
    public const int MaxFullNameLength = 120;

    /// <summary> maximum allowed length for an email address. </summary>
    public const int MaxEmailLength = 254;

    /// <summary>Returned when the provided email format or length is invalid.</summary>
    public static readonly Error InvalidEmail = Error.Validation(
        "User.InvalidEmail",
        "A valid email address up to 254 characters is required.");

    /// <summary>Returned when the provided full name is empty or exceeds the maximum length.</summary>
    public static readonly Error InvalidFullName = Error.Validation(
        "User.InvalidFullName",
        $"Full name is required and cannot exceed {MaxFullNameLength} characters.");

    /// <summary>Returned when attempting to register with an email address that already exists.</summary>
    public static readonly Error EmailAlreadyInUse = Error.Conflict(
        "User.EmailAlreadyInUse",
        "An account with the specified email address already exists.");

    /// <summary>Returned when email or password verification fails during login or password change.</summary>
    public static readonly Error InvalidCredentials = Error.Unauthorized(
        "Auth.InvalidCredentials",
        "The provided email or password is incorrect.");

    /// <summary>Returned when login is attempted before confirming the account email address.</summary>
    public static readonly Error EmailNotConfirmed = Error.Forbidden(
        "Auth.EmailNotConfirmed",
        "The email address for this account has not been confirmed yet.");

    /// <summary>Returned when an inactive/deactivated user attempts to authenticate or refresh a session.</summary>
    public static readonly Error AccountDeactivated = Error.Forbidden(
        "Auth.AccountDeactivated",
        "This user account has been deactivated.");

    /// <summary>Returned when a refresh, email confirmation, or password reset token is invalid, expired, or already used.</summary>
    public static readonly Error InvalidOrExpiredToken = Error.Unauthorized(
        "Auth.InvalidOrExpiredToken",
        "The provided security token is invalid, expired, or has already been used.");

    /// <summary>Returned when the current password supplied during password change does not match.</summary>
    public static readonly Error InvalidCurrentPassword = Error.Validation(
        "User.InvalidCurrentPassword",
        "The current password is incorrect.");

    /// <summary>Returned when an administrator attempts to deactivate their own account.</summary>
    public static readonly Error CannotDeactivateSelf = Error.Problem(
        "Admin.CannotDeactivateSelf",
        "An administrator cannot deactivate their own account.");

    /// <summary>Creates a not-found error for a user identifier.</summary>
    /// <param name="userId">The user identifier that could not be found.</param>
    /// <returns>A structured not-found <see cref="Error"/>.</returns>
    public static Error NotFound(Guid userId) => Error.NotFound(
        "User.NotFound",
        $"User with ID '{userId}' was not found.");
}
