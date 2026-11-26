using FluentValidation;
using FluentValidation.Results;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Application.Abstractions.Behaviors;

/// <summary>
/// Provides decorator implementations that run all registered <see cref="IValidator{T}"/> instances
/// prior to invoking the inner CQRS handler, converting failures into a <see cref="ValidationError"/> result.
/// </summary>
public static class ValidationDecorator
{
    /// <summary>
    /// Validates commands that do not return a payload value.
    /// </summary>
    /// <typeparam name="TCommand">The command type.</typeparam>
    public sealed class CommandBaseHandler<TCommand>(
        ICommandHandler<TCommand> innerHandler,
        IEnumerable<IValidator<TCommand>> validators) : ICommandHandler<TCommand>
        where TCommand : ICommand
    {
        /// <inheritdoc />
        public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
        {
            ValidationFailure[] failures = await ValidateAsync(command, validators, cancellationToken);
            if (failures.Length > 0)
            {
                return Result.Failure(CreateValidationError(failures));
            }

            return await innerHandler.HandleAsync(command, cancellationToken);
        }
    }

    /// <summary>
    /// Validates commands that return a response payload.
    /// </summary>
    /// <typeparam name="TCommand">The command type.</typeparam>
    /// <typeparam name="TResponse">The response payload type.</typeparam>
    public sealed class CommandHandler<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> innerHandler,
        IEnumerable<IValidator<TCommand>> validators) : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        /// <inheritdoc />
        public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
        {
            ValidationFailure[] failures = await ValidateAsync(command, validators, cancellationToken);
            if (failures.Length > 0)
            {
                return Result.Failure<TResponse>(CreateValidationError(failures));
            }

            return await innerHandler.HandleAsync(command, cancellationToken);
        }
    }

    /// <summary>
    /// Validates read queries (e.g. pagination bounds and filter ranges).
    /// </summary>
    /// <typeparam name="TQuery">The query type.</typeparam>
    /// <typeparam name="TResponse">The query response type.</typeparam>
    public sealed class QueryHandler<TQuery, TResponse>(
        IQueryHandler<TQuery, TResponse> innerHandler,
        IEnumerable<IValidator<TQuery>> validators) : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        /// <inheritdoc />
        public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken = default)
        {
            ValidationFailure[] failures = await ValidateAsync(query, validators, cancellationToken);
            if (failures.Length > 0)
            {
                return Result.Failure<TResponse>(CreateValidationError(failures));
            }

            return await innerHandler.HandleAsync(query, cancellationToken);
        }
    }

    private static async Task<ValidationFailure[]> ValidateAsync<TRequest>(
        TRequest request,
        IEnumerable<IValidator<TRequest>> validators,
        CancellationToken cancellationToken)
    {
        IValidator<TRequest>[] validatorArray = validators as IValidator<TRequest>[] ?? validators.ToArray();
        if (validatorArray.Length == 0)
        {
            return [];
        }

        var context = new ValidationContext<TRequest>(request);

        ValidationResult[] validationResults = await Task.WhenAll(
            validatorArray.Select(v => v.ValidateAsync(context, cancellationToken)));

        return validationResults
            .Where(r => !r.IsValid)
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToArray();
    }

    private static ValidationError CreateValidationError(ValidationFailure[] failures)
    {
        List<Error> errors = failures
            .Select(f => Error.Validation(
                string.IsNullOrWhiteSpace(f.PropertyName) ? f.ErrorCode : f.PropertyName,
                f.ErrorMessage))
            .ToList();

        return new ValidationError(errors);
    }
}
