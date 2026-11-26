using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Api.Infrastructure;

/// <summary>
/// Translates domain and application <see cref="Error"/> instances into RFC 9457 <c>ProblemDetails</c> HTTP responses.
/// </summary>
public static class ApiResults
{
    /// <summary>
    /// Converts a failed <see cref="Result"/> or <see cref="Error"/> into a standardized <c>ProblemDetails</c> <see cref="IResult"/>.
    /// </summary>
    /// <param name="error">The structured error returned by a command or query handler.</param>
    /// <returns>An <see cref="IResult"/> formatted according to RFC 9457.</returns>
    public static IResult Problem(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return Results.Problem(
            title: GetTitle(error),
            detail: GetDetail(error),
            type: GetProblemTypeUri(error.Type),
            statusCode: GetStatusCode(error.Type),
            extensions: GetExtensions(error));
    }

    private static string GetTitle(Error error) =>
        error.Type switch
        {
            ErrorType.Validation => "Validation failure",
            ErrorType.Problem => "Business rule violation",
            ErrorType.NotFound => "Resource not found",
            ErrorType.Conflict => "Resource conflict",
            ErrorType.Unauthorized => "Unauthorized",
            ErrorType.Forbidden => "Forbidden",
            _ => "Server failure"
        };

    private static string GetDetail(Error error) =>
        string.IsNullOrWhiteSpace(error.Description)
            ? "An unexpected error occurred."
            : error.Description;

    private static string GetProblemTypeUri(ErrorType errorType) =>
        errorType switch
        {
            ErrorType.Validation => "https://tools.ietf.org/html/rfc9110#section-15.5.1",
            ErrorType.Unauthorized => "https://tools.ietf.org/html/rfc9110#section-15.5.2",
            ErrorType.Forbidden => "https://tools.ietf.org/html/rfc9110#section-15.5.4",
            ErrorType.NotFound => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
            ErrorType.Conflict => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
            ErrorType.Problem => "https://tools.ietf.org/html/rfc9110#section-15.5.21",
            _ => "https://tools.ietf.org/html/rfc9110#section-15.6.1"
        };

    private static int GetStatusCode(ErrorType errorType) =>
        errorType switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Problem => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status500InternalServerError
        };

    private static Dictionary<string, object?> GetExtensions(Error error)
    {
        var extensions = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["errorCode"] = error.Code
        };

        if (error is ValidationError validationError)
        {
            Dictionary<string, string[]> groupedErrors = validationError.Errors
                .GroupBy(e => e.Code, StringComparer.Ordinal)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.Description).ToArray(),
                    StringComparer.Ordinal);

            extensions["errors"] = groupedErrors;
        }

        return extensions;
    }
}
