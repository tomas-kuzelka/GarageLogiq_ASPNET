namespace GarageLogiq.Application.Abstractions.Notifications;

/// <summary>
/// Abstraction for dispatching transactional account emails (logged in Development, SMTP/API in Production).
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Sends an email confirmation token/link to a newly registered user.
    /// </summary>
    /// <param name="recipientEmail">The recipient's email address.</param>
    /// <param name="fullName">The recipient's display name.</param>
    /// <param name="rawToken">The single-use confirmation token.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    Task SendEmailConfirmationAsync(
        string recipientEmail,
        string fullName,
        string rawToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a password reset token/link to a user requesting account recovery.
    /// </summary>
    /// <param name="recipientEmail">The recipient's email address.</param>
    /// <param name="fullName">The recipient's display name.</param>
    /// <param name="rawToken">The single-use password reset token.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    Task SendPasswordResetAsync(
        string recipientEmail,
        string fullName,
        string rawToken,
        CancellationToken cancellationToken = default);
}
