using System.Diagnostics;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace GarageLogiq.Application.Abstractions.Behaviors;

/// <summary>
/// Provides decorator implementations that log execution lifecycle, duration, and structured failure codes
/// for all CQRS commands and queries.
/// </summary>
public static partial class LoggingDecorator
{
    /// <summary>
    /// Logs execution of commands without a payload response.
    /// </summary>
    /// <typeparam name="TCommand">The command type.</typeparam>
    public sealed class CommandBaseHandler<TCommand>(
        ICommandHandler<TCommand> innerHandler,
        ILogger<CommandBaseHandler<TCommand>> logger) : ICommandHandler<TCommand>
        where TCommand : ICommand
    {
        /// <inheritdoc />
        public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
        {
            string requestName = typeof(TCommand).Name;
            LogHandlingRequest(logger, requestName);
            long startTimestamp = Stopwatch.GetTimestamp();

            Result result = await innerHandler.HandleAsync(command, cancellationToken);
            double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

            if (result.IsSuccess)
            {
                LogRequestSucceeded(logger, requestName, elapsedMs);
            }
            else
            {
                LogRequestFailed(logger, requestName, result.Error.Code, result.Error.Type, elapsedMs);
            }

            return result;
        }
    }

    /// <summary>
    /// Logs execution of commands with a typed payload response.
    /// </summary>
    /// <typeparam name="TCommand">The command type.</typeparam>
    /// <typeparam name="TResponse">The response payload type.</typeparam>
    public sealed class CommandHandler<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> innerHandler,
        ILogger<CommandHandler<TCommand, TResponse>> logger) : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        /// <inheritdoc />
        public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken = default)
        {
            string requestName = typeof(TCommand).Name;
            LogHandlingRequest(logger, requestName);
            long startTimestamp = Stopwatch.GetTimestamp();

            Result<TResponse> result = await innerHandler.HandleAsync(command, cancellationToken);
            double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

            if (result.IsSuccess)
            {
                LogRequestSucceeded(logger, requestName, elapsedMs);
            }
            else
            {
                LogRequestFailed(logger, requestName, result.Error.Code, result.Error.Type, elapsedMs);
            }

            return result;
        }
    }

    /// <summary>
    /// Logs execution of read queries.
    /// </summary>
    /// <typeparam name="TQuery">The query type.</typeparam>
    /// <typeparam name="TResponse">The query response type.</typeparam>
    public sealed class QueryHandler<TQuery, TResponse>(
        IQueryHandler<TQuery, TResponse> innerHandler,
        ILogger<QueryHandler<TQuery, TResponse>> logger) : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        /// <inheritdoc />
        public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken = default)
        {
            string requestName = typeof(TQuery).Name;
            LogHandlingRequest(logger, requestName);
            long startTimestamp = Stopwatch.GetTimestamp();

            Result<TResponse> result = await innerHandler.HandleAsync(query, cancellationToken);
            double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

            if (result.IsSuccess)
            {
                LogRequestSucceeded(logger, requestName, elapsedMs);
            }
            else
            {
                LogRequestFailed(logger, requestName, result.Error.Code, result.Error.Type, elapsedMs);
            }

            return result;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Handling request {RequestName}")]
    private static partial void LogHandlingRequest(ILogger logger, string requestName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Completed request {RequestName} successfully in {ElapsedMs:F2} ms")]
    private static partial void LogRequestSucceeded(ILogger logger, string requestName, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Completed request {RequestName} with error {ErrorCode} ({ErrorType}) in {ElapsedMs:F2} ms")]
    private static partial void LogRequestFailed(ILogger logger, string requestName, string errorCode, ErrorType errorType, double elapsedMs);
}
