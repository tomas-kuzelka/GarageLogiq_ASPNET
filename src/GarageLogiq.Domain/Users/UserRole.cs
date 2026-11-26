namespace GarageLogiq.Domain.Users;

/// <summary>
/// Defines system-wide authorization roles assigned to user accounts.
/// </summary>
public enum UserRole
{
    /// <summary>Standard authenticated vehicle owner.</summary>
    User = 0,

    /// <summary>System administrator with user-management privileges in addition to standard user capabilities.</summary>
    Admin = 1
}

/// <summary>
/// Distinguishes the security purpose of one-time hashed user action tokens.
/// </summary>
public enum UserTokenPurpose
{
    /// <summary>Token issued to verify ownership of a newly registered email address.</summary>
    EmailConfirmation = 0,

    /// <summary>Token issued to authorize resetting a forgotten account password.</summary>
    PasswordReset = 1
}
