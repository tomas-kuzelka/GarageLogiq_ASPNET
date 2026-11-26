using GarageLogiq.Application.Abstractions.Notifications;
using Microsoft.Extensions.Logging;

namespace GarageLogiq.Infrastructure.Notifications;

/// <summary>
/// Development <see cref="IEmailSender"/> implementation that outputs account verification and password reset
/// tokens to structured application logs without requiring an external SMTP server.
/// </summary>
public sealed partial class DevelopmentLogEmailSender(ILogger<DevelopmentLogEmailSender> logger) : IEmailSender
{
    /// <inheritdoc />
    public Task SendEmailConfirmationAsync(
        string recipientEmail,
        string fullName,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        LogEmailConfirmationDispatched(logger, recipientEmail, fullName, rawToken);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SendPasswordResetAsync(
        string recipientEmail,
        string fullName,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        LogPasswordResetDispatched(logger, recipientEmail, fullName, rawToken);
        return Task.CompletedTask;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[DEV EMAIL] Email confirmation for {RecipientEmail} ({FullName}). Token: {ConfirmationToken}")]
    private static partial void LogEmailConfirmationDispatched(
        ILogger logger,
        string recipientEmail,
        string fullName,
        string confirmationToken);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[DEV EMAIL] Password reset requested for {RecipientEmail} ({FullName}). Token: {ResetToken}")]
    private static partial void LogPasswordResetDispatched(
        ILogger logger,
        string recipientEmail,
        string fullName,
        string resetToken);
}
