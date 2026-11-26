using System.Diagnostics.CodeAnalysis;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Common;

/// <summary>
/// Value object representing an uppercase 3-letter ISO 4217 currency code (e.g. <c>CZK</c>, <c>EUR</c>).
/// </summary>
public sealed record CurrencyCode
{
    /// <summary>Structured validation error returned when a currency code is not a valid 3-letter ASCII code.</summary>
    public static readonly Error InvalidFormat = Error.Validation(
        "Currency.InvalidCode",
        "Currency code must consist of exactly 3 ASCII letters (ISO 4217, e.g. CZK or EUR).");

    private CurrencyCode(string value)
    {
        Value = value;
    }

    /// <summary>Gets the 3-letter uppercase ISO currency code.</summary>
    public string Value { get; }

    /// <summary>
    /// Implicitly converts a <see cref="CurrencyCode"/> to its 3-letter string representation.
    /// </summary>
    /// <param name="currencyCode">The currency code value object.</param>
    [SuppressMessage("Usage", "CA2225:Operator overloads have named alternates", Justification = "Value and ToString() provide explicit access.")]
    public static implicit operator string(CurrencyCode currencyCode)
    {
        ArgumentNullException.ThrowIfNull(currencyCode);
        return currencyCode.Value;
    }

    /// <summary>
    /// Validates and creates an uppercase 3-letter <see cref="CurrencyCode"/>.
    /// </summary>
    /// <param name="rawCode">The raw currency code input.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the normalized <see cref="CurrencyCode"/> or a validation error.</returns>
    public static Result<CurrencyCode> Create(string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return Result.Failure<CurrencyCode>(InvalidFormat);
        }

        string normalized = rawCode.Trim().ToUpperInvariant();
        if (normalized.Length != 3 || !normalized.All(char.IsAsciiLetterUpper))
        {
            return Result.Failure<CurrencyCode>(InvalidFormat);
        }

        return Result.Success(new CurrencyCode(normalized));
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
