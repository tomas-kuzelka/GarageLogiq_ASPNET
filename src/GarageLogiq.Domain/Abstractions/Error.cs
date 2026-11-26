namespace GarageLogiq.Domain.Abstractions;

/// <summary>
/// Categorizes domain and application errors so presentation layers can map them deterministically to transport responses.
/// </summary>
public enum ErrorType
{
    /// <summary>Represents a general unexpected failure.</summary>
    Failure = 0,

    /// <summary>Represents an input or domain invariant validation failure (HTTP 400).</summary>
    Validation = 1,

    /// <summary>Represents a business rule violation that cannot be processed (HTTP 422).</summary>
    Problem = 2,

    /// <summary>Represents a requested resource that does not exist or is not visible to the caller (HTTP 404).</summary>
    NotFound = 3,

    /// <summary>Represents a state or uniqueness conflict (HTTP 409).</summary>
    Conflict = 4,

    /// <summary>Represents missing or invalid authentication credentials (HTTP 401).</summary>
    Unauthorized = 5,

    /// <summary>Represents insufficient permissions for an authenticated caller (HTTP 403).</summary>
    Forbidden = 6
}

/// <summary>
/// Represents a structured domain or application error with a machine-readable code and human-readable description.
/// </summary>
/// <param name="Code">A stable, machine-readable error code (e.g. <c>Vehicle.NotFound</c>).</param>
/// <param name="Description">A human-readable explanation of the error.</param>
/// <param name="Type">The semantic category of the error.</param>
public record Error(string Code, string Description, ErrorType Type)
{
    /// <summary>
    /// Represents the absence of an error on successful results.
    /// </summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    /// <summary>
    /// Represents an error when a required value is unexpectedly null.
    /// </summary>
    public static readonly Error NullValue = new(
        "General.NullValue",
        "A null value was provided where a valid value was required.",
        ErrorType.Validation);

    /// <summary>Creates a validation error.</summary>
    /// <param name="code">The machine-readable error code.</param>
    /// <param name="description">The human-readable description.</param>
    /// <returns>A new validation <see cref="Error"/>.</returns>
    public static Error Validation(string code, string description) =>
        new(code, description, ErrorType.Validation);

    /// <summary>Creates a business rule problem error.</summary>
    /// <param name="code">The machine-readable error code.</param>
    /// <param name="description">The human-readable description.</param>
    /// <returns>A new problem <see cref="Error"/>.</returns>
    public static Error Problem(string code, string description) =>
        new(code, description, ErrorType.Problem);

    /// <summary>Creates a resource not-found error.</summary>
    /// <param name="code">The machine-readable error code.</param>
    /// <param name="description">The human-readable description.</param>
    /// <returns>A new not-found <see cref="Error"/>.</returns>
    public static Error NotFound(string code, string description) =>
        new(code, description, ErrorType.NotFound);

    /// <summary>Creates a state or uniqueness conflict error.</summary>
    /// <param name="code">The machine-readable error code.</param>
    /// <param name="description">The human-readable description.</param>
    /// <returns>A new conflict <see cref="Error"/>.</returns>
    public static Error Conflict(string code, string description) =>
        new(code, description, ErrorType.Conflict);

    /// <summary>Creates an unauthorized error.</summary>
    /// <param name="code">The machine-readable error code.</param>
    /// <param name="description">The human-readable description.</param>
    /// <returns>A new unauthorized <see cref="Error"/>.</returns>
    public static Error Unauthorized(string code, string description) =>
        new(code, description, ErrorType.Unauthorized);

    /// <summary>Creates a forbidden error.</summary>
    /// <param name="code">The machine-readable error code.</param>
    /// <param name="description">The human-readable description.</param>
    /// <returns>A new forbidden <see cref="Error"/>.</returns>
    public static Error Forbidden(string code, string description) =>
        new(code, description, ErrorType.Forbidden);
}

/// <summary>
/// Represents an aggregate validation error containing one or more individual field or rule errors.
/// </summary>
/// <param name="Errors">The collection of individual validation errors.</param>
public sealed record ValidationError(IReadOnlyList<Error> Errors)
    : Error("General.Validation", "One or more validation errors occurred.", ErrorType.Validation)
{
    /// <summary>
    /// Creates a <see cref="ValidationError"/> by collecting errors from all failed <see cref="Result"/> instances.
    /// </summary>
    /// <param name="results">The sequence of results to inspect.</param>
    /// <returns>A <see cref="ValidationError"/> containing all failure errors.</returns>
    public static ValidationError FromResults(IEnumerable<Result> results) =>
        new(results.Where(r => r.IsFailure).Select(r => r.Error).ToList());
}
