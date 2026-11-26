using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Application.Abstractions.Messaging;

/// <summary>
/// Defines a handler for a read-only query.
/// </summary>
/// <typeparam name="TQuery">The query type to handle.</typeparam>
/// <typeparam name="TResponse">The read-model response type.</typeparam>
public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    /// <summary>
    /// Executes the query asynchronously and returns the projected read model.
    /// </summary>
    /// <param name="query">The query parameters.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A <see cref="Result{TValue}"/> containing the projected response or an error.</returns>
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
}
