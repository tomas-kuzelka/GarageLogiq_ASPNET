using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Application.Abstractions.Messaging;

/// <summary>
/// Defines a handler for a command that does not return a value payload.
/// </summary>
/// <typeparam name="TCommand">The command type to handle.</typeparam>
public interface ICommandHandler<in TCommand>
    where TCommand : ICommand
{
    /// <summary>
    /// Executes the command asynchronously.
    /// </summary>
    /// <param name="command">The command instance.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A <see cref="Result"/> representing success or a domain/validation error.</returns>
    Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
}

/// <summary>
/// Defines a handler for a command that produces a response value on success.
/// </summary>
/// <typeparam name="TCommand">The command type to handle.</typeparam>
/// <typeparam name="TResponse">The response payload type.</typeparam>
public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    /// <summary>
    /// Executes the command asynchronously and returns a typed result.
    /// </summary>
    /// <param name="command">The command instance.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the response value or an error.</returns>
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
}
