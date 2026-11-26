using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Users;

/// <summary>
/// Aggregate root representing a registered GarageLogiq user account, its role, and lifecycle state.
/// </summary>
public sealed class User : AggregateRoot<Guid>
{
    private User()
    {
    }

    private User(
        Guid id,
        Email email,
        string passwordHash,
        string fullName,
        UserRole role,
        bool emailConfirmed)
        : base(id)
    {
        Email = email;
        PasswordHash = passwordHash;
        FullName = fullName;
        Role = role;
        EmailConfirmed = emailConfirmed;
        IsActive = true;
    }

    /// <summary>Gets the user's normalized email address.</summary>
    public Email Email { get; private set; } = null!;

    /// <summary>Gets the cryptographic password hash (PBKDF2-HMAC-SHA512).</summary>
    public string PasswordHash { get; private set; } = string.Empty;

    /// <summary>Gets the display full name of the user.</summary>
    public string FullName { get; private set; } = string.Empty;

    /// <summary>Gets the authorization role assigned to the user.</summary>
    public UserRole Role { get; private set; }

    /// <summary>Gets a value indicating whether the user's email address has been verified.</summary>
    public bool EmailConfirmed { get; private set; }

    /// <summary>Gets a value indicating whether the user account is active and permitted to sign in.</summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// Registers a new <see cref="User"/> aggregate root after enforcing domain invariants.
    /// </summary>
    /// <param name="email">The validated email value object.</param>
    /// <param name="passwordHash">The pre-computed cryptographic password hash.</param>
    /// <param name="fullName">The user's display name.</param>
    /// <param name="occurredOnUtc">The UTC timestamp of registration.</param>
    /// <param name="role">The role assigned to the account (defaults to <see cref="UserRole.User"/>).</param>
    /// <param name="emailConfirmed">Whether the email is pre-confirmed (e.g. for seeded accounts).</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the newly created <see cref="User"/> or a validation error.</returns>
    public static Result<User> Register(
        Email email,
        string passwordHash,
        string? fullName,
        DateTimeOffset occurredOnUtc,
        UserRole role = UserRole.User,
        bool emailConfirmed = false)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        Result<string> validatedName = ValidateFullName(fullName);
        if (validatedName.IsFailure)
        {
            return Result.Failure<User>(validatedName.Error);
        }

        var user = new User(
            Guid.CreateVersion7(),
            email,
            passwordHash,
            validatedName.Value,
            role,
            emailConfirmed);

        user.RaiseDomainEvent(new UserRegisteredDomainEvent(user.Id, email.Value, occurredOnUtc));

        return Result.Success(user);
    }

    /// <summary>
    /// Verifies that the user account is permitted to authenticate under the active security policy.
    /// </summary>
    /// <param name="requireConfirmedEmail">Whether unconfirmed email addresses are blocked from signing in.</param>
    /// <returns>A <see cref="Result"/> indicating whether sign-in is allowed.</returns>
    public Result EnsureCanSignIn(bool requireConfirmedEmail)
    {
        if (!IsActive)
        {
            return Result.Failure(UserErrors.AccountDeactivated);
        }

        if (requireConfirmedEmail && !EmailConfirmed)
        {
            return Result.Failure(UserErrors.EmailNotConfirmed);
        }

        return Result.Success();
    }

    /// <summary>
    /// Marks the user's email address as confirmed.
    /// </summary>
    public void ConfirmEmail() => EmailConfirmed = true;

    /// <summary>
    /// Updates the user's profile display name.
    /// </summary>
    /// <param name="fullName">The new full name.</param>
    /// <returns>A <see cref="Result"/> indicating success or a validation error.</returns>
    public Result UpdateProfile(string? fullName)
    {
        Result<string> validatedName = ValidateFullName(fullName);
        if (validatedName.IsFailure)
        {
            return Result.Failure(validatedName.Error);
        }

        FullName = validatedName.Value;
        return Result.Success();
    }

    /// <summary>
    /// Replaces the stored password hash with a newly computed cryptographic hash.
    /// </summary>
    /// <param name="newPasswordHash">The new password hash.</param>
    public void ChangePassword(string newPasswordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);
        PasswordHash = newPasswordHash;
    }

    /// <summary>
    /// Activates or deactivates the user account.
    /// </summary>
    /// <param name="isActive">The target active status.</param>
    /// <param name="actingAdminUserId">The identifier of the administrator performing the change.</param>
    /// <returns>A <see cref="Result"/> indicating success or a domain rule violation.</returns>
    public Result SetActiveStatus(bool isActive, Guid actingAdminUserId)
    {
        if (!isActive && Id == actingAdminUserId)
        {
            return Result.Failure(UserErrors.CannotDeactivateSelf);
        }

        IsActive = isActive;
        return Result.Success();
    }

    private static Result<string> ValidateFullName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return Result.Failure<string>(UserErrors.InvalidFullName);
        }

        string trimmed = fullName.Trim();
        return trimmed.Length > UserErrors.MaxFullNameLength
            ? Result.Failure<string>(UserErrors.InvalidFullName)
            : Result.Success(trimmed);
    }
}
