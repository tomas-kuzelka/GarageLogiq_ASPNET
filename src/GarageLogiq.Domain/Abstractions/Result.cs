using System.Diagnostics.CodeAnalysis;

namespace GarageLogiq.Domain.Abstractions;

/// <summary>
/// Represents the outcome of an operation that can either succeed or fail with a structured <see cref="Abstractions.Error"/>,
/// avoiding exceptions for expected domain and validation failures.
/// </summary>
public class Result
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Result"/> class.
    /// </summary>
    /// <param name="isSuccess">Indicates whether the operation succeeded.</param>
    /// <param name="error">The associated error, or <see cref="Error.None"/> when successful.</param>
    /// <exception cref="ArgumentException">Thrown when success/error invariants are violated.</exception>
    protected Result(bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None)
        {
            throw new ArgumentException("A successful result cannot carry an error.", nameof(error));
        }

        if (!isSuccess && error == Error.None)
        {
            throw new ArgumentException("A failed result must specify a non-empty error.", nameof(error));
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    /// <summary>
    /// Gets a value indicating whether the operation succeeded.
    /// </summary>
    public bool IsSuccess { get; }

    /// <summary>
    /// Gets a value indicating whether the operation failed.
    /// </summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>
    /// Gets the error associated with a failed operation, or <see cref="Error.None"/> on success.
    /// </summary>
    public Error Error { get; }

    /// <summary>Creates a successful result without a return value.</summary>
    /// <returns>A successful <see cref="Result"/>.</returns>
    public static Result Success() => new(true, Error.None);

    /// <summary>Creates a successful result carrying the specified value.</summary>
    /// <typeparam name="TValue">The type of the value.</typeparam>
    /// <param name="value">The value produced by the operation.</param>
    /// <returns>A successful <see cref="Result{TValue}"/>.</returns>
    public static Result<TValue> Success<TValue>(TValue value) => new(value, true, Error.None);

    /// <summary>Creates a failed result with the specified error.</summary>
    /// <param name="error">The non-empty error describing the failure.</param>
    /// <returns>A failed <see cref="Result"/>.</returns>
    public static Result Failure(Error error) => new(false, error);

    /// <summary>Creates a failed generic result with the specified error.</summary>
    /// <typeparam name="TValue">The expected value type had the operation succeeded.</typeparam>
    /// <param name="error">The non-empty error describing the failure.</param>
    /// <returns>A failed <see cref="Result{TValue}"/>.</returns>
    public static Result<TValue> Failure<TValue>(Error error) => new(default, false, error);
}

/// <summary>
/// Represents the outcome of an operation that returns a value of type <typeparamref name="TValue"/> on success
/// or a structured <see cref="Error"/> on failure.
/// </summary>
/// <typeparam name="TValue">The type of the encapsulated value.</typeparam>
public sealed class Result<TValue> : Result
{
    private readonly TValue? _value;

    internal Result(TValue? value, bool isSuccess, Error error)
        : base(isSuccess, error)
    {
        _value = value;
    }

    /// <summary>
    /// Gets the encapsulated value when <see cref="Result.IsSuccess"/> is <see langword="true"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when accessed on a failed result.</exception>
    [NotNull]
    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("The value of a failure result cannot be accessed.");
}

/// <summary>
/// Provides functional pattern-matching extension methods for <see cref="Result"/> and <see cref="Result{TValue}"/>.
/// </summary>
public static class ResultExtensions
{
    /// <summary>
    /// Evaluates one of the provided functions depending on whether the <paramref name="result"/> succeeded or failed.
    /// </summary>
    /// <typeparam name="TOut">The output type returned by both branches.</typeparam>
    /// <param name="result">The result to match.</param>
    /// <param name="onSuccess">The function invoked when the result is successful.</param>
    /// <param name="onFailure">The function invoked with the <see cref="Error"/> when the result failed.</param>
    /// <returns>The value produced by the executed branch.</returns>
    public static TOut Match<TOut>(
        this Result result,
        Func<TOut> onSuccess,
        Func<Error, TOut> onFailure)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return result.IsSuccess ? onSuccess() : onFailure(result.Error);
    }

    /// <summary>
    /// Evaluates one of the provided functions depending on whether the generic <paramref name="result"/> succeeded or failed.
    /// </summary>
    /// <typeparam name="TIn">The encapsulated value type of the result.</typeparam>
    /// <typeparam name="TOut">The output type returned by both branches.</typeparam>
    /// <param name="result">The generic result to match.</param>
    /// <param name="onSuccess">The function invoked with the value when the result is successful.</param>
    /// <param name="onFailure">The function invoked with the <see cref="Error"/> when the result failed.</param>
    /// <returns>The value produced by the executed branch.</returns>
    public static TOut Match<TIn, TOut>(
        this Result<TIn> result,
        Func<TIn, TOut> onSuccess,
        Func<Error, TOut> onFailure)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);
    }
}
