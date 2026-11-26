using System.Diagnostics.CodeAnalysis;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Users;

/// <summary>
/// Value object representing a normalized, syntactically validated email address.
/// </summary>
public sealed record Email
{
    private Email(string value)
    {
        Value = value;
    }

    /// <summary>
    /// Gets the normalized lowercase email address string.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Implicitly converts an <see cref="Email"/> value object to its underlying string representation.
    /// </summary>
    /// <param name="email">The email value object.</param>
    [SuppressMessage("Usage", "CA2225:Operator overloads have named alternates", Justification = "Value property and ToString() provide explicit string access.")]
    public static implicit operator string(Email email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.Value;
    }

    /// <summary>
    /// Validates and creates a normalized <see cref="Email"/> value object.
    /// </summary>
    /// <param name="rawEmail">The raw email input string.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the normalized <see cref="Email"/> or <see cref="UserErrors.InvalidEmail"/>.</returns>
    public static Result<Email> Create(string? rawEmail)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            return Result.Failure<Email>(UserErrors.InvalidEmail);
        }

        string normalized = rawEmail.Trim().ToLowerInvariant();
        if (normalized.Length > UserErrors.MaxEmailLength)
        {
            return Result.Failure<Email>(UserErrors.InvalidEmail);
        }

        int atIndex = normalized.IndexOf('@', StringComparison.Ordinal);
        if (atIndex <= 0 || atIndex != normalized.LastIndexOf('@') || atIndex == normalized.Length - 1)
        {
            return Result.Failure<Email>(UserErrors.InvalidEmail);
        }

        string domainPart = normalized[(atIndex + 1)..];
        if (!domainPart.Contains('.', StringComparison.Ordinal) ||
            domainPart.StartsWith('.') ||
            domainPart.EndsWith('.') ||
            normalized.Contains(' ', StringComparison.Ordinal))
        {
            return Result.Failure<Email>(UserErrors.InvalidEmail);
        }

        return Result.Success(new Email(normalized));
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
