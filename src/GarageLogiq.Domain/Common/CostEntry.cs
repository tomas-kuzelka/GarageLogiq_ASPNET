using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Common;

/// <summary>
/// Structured domain errors for monetary amounts and multi-currency cost entries.
/// </summary>
public static class CostErrors
{
    /// <summary>Maximum allowed monetary amount for a single operational record.</summary>
    public const decimal MaxAmount = 10_000_000m;

    /// <summary>Returned when a monetary amount is negative or exceeds <see cref="MaxAmount"/>.</summary>
    public static readonly Error InvalidAmount = Error.Validation(
        "Cost.InvalidAmount",
        $"Monetary amount must be between 0 and {MaxAmount:N0}.");

    /// <summary>Returned when a foreign-currency payment omits the converted amount in the vehicle's base currency.</summary>
    public static readonly Error ForeignCurrencyRequiresBaseAmount = Error.Validation(
        "Cost.ForeignCurrencyRequiresBaseAmount",
        "When OriginalCurrency differs from the vehicle's BaseCurrency, BaseAmount (in the vehicle's base currency) must be provided.");

    /// <summary>Returned when OriginalCurrency matches BaseCurrency, yet a conflicting BaseAmount was supplied.</summary>
    public static readonly Error MismatchedSameCurrencyAmount = Error.Validation(
        "Cost.MismatchedSameCurrencyAmount",
        "When OriginalCurrency equals the vehicle's BaseCurrency, BaseAmount must match OriginalAmount or be omitted.");
}

/// <summary>
/// Value object capturing both the original payment amount/currency (e.g. <c>EUR</c> abroad)
/// and the settled amount in the vehicle's base accounting currency (e.g. <c>CZK</c>) for exact TCO aggregation.
/// </summary>
public sealed record CostEntry
{
    private CostEntry()
    {
    }

    private CostEntry(decimal originalAmount, CurrencyCode originalCurrency, decimal baseAmount)
    {
        OriginalAmount = originalAmount;
        OriginalCurrency = originalCurrency;
        BaseAmount = baseAmount;
    }

    /// <summary>Gets the payment amount in <see cref="OriginalCurrency"/> rounded to 2 decimal places.</summary>
    public decimal OriginalAmount { get; private set; }

    /// <summary>Gets the ISO 4217 currency code in which the transaction originally took place.</summary>
    public CurrencyCode OriginalCurrency { get; private set; } = null!;

    /// <summary>Gets the settled cost in the vehicle's <c>BaseCurrency</c> rounded to 2 decimal places.</summary>
    public decimal BaseAmount { get; private set; }

    /// <summary>
    /// Validates and creates a <see cref="CostEntry"/> aligned with the target vehicle's base currency.
    /// </summary>
    /// <param name="originalAmount">The transaction amount in <paramref name="originalCurrencyCode"/>.</param>
    /// <param name="originalCurrencyCode">Optional currency code; defaults to <paramref name="vehicleBaseCurrency"/> when blank.</param>
    /// <param name="baseAmount">Optional settled amount in <paramref name="vehicleBaseCurrency"/> (required for non-zero foreign-currency payments).</param>
    /// <param name="vehicleBaseCurrency">The owning vehicle's base accounting currency.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the validated <see cref="CostEntry"/> or an error.</returns>
    public static Result<CostEntry> Create(
        decimal originalAmount,
        string? originalCurrencyCode,
        decimal? baseAmount,
        CurrencyCode vehicleBaseCurrency)
    {
        ArgumentNullException.ThrowIfNull(vehicleBaseCurrency);

        if (originalAmount is < 0m or > CostErrors.MaxAmount)
        {
            return Result.Failure<CostEntry>(CostErrors.InvalidAmount);
        }

        CurrencyCode originalCurrency = vehicleBaseCurrency;
        if (!string.IsNullOrWhiteSpace(originalCurrencyCode))
        {
            Result<CurrencyCode> parsedCurrency = CurrencyCode.Create(originalCurrencyCode);
            if (parsedCurrency.IsFailure)
            {
                return Result.Failure<CostEntry>(parsedCurrency.Error);
            }

            originalCurrency = parsedCurrency.Value;
        }

        decimal roundedOriginal = Math.Round(originalAmount, 2, MidpointRounding.AwayFromZero);

        if (originalCurrency == vehicleBaseCurrency)
        {
            if (baseAmount.HasValue)
            {
                decimal roundedProvidedBase = Math.Round(baseAmount.Value, 2, MidpointRounding.AwayFromZero);
                if (roundedProvidedBase != roundedOriginal)
                {
                    return Result.Failure<CostEntry>(CostErrors.MismatchedSameCurrencyAmount);
                }
            }

            return Result.Success(new CostEntry(roundedOriginal, originalCurrency, roundedOriginal));
        }

        if (roundedOriginal == 0m)
        {
            return Result.Success(new CostEntry(0m, originalCurrency, 0m));
        }

        if (!baseAmount.HasValue)
        {
            return Result.Failure<CostEntry>(CostErrors.ForeignCurrencyRequiresBaseAmount);
        }

        if (baseAmount.Value is <= 0m or > CostErrors.MaxAmount)
        {
            return Result.Failure<CostEntry>(CostErrors.InvalidAmount);
        }

        decimal roundedBase = Math.Round(baseAmount.Value, 2, MidpointRounding.AwayFromZero);
        return Result.Success(new CostEntry(roundedOriginal, originalCurrency, roundedBase));
    }
}
