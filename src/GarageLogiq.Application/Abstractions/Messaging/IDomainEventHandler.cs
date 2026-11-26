using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Application.Abstractions.Messaging;

/// <summary>
/// Defines an in-process handler for a specific <see cref="IDomainEvent"/> raised by an aggregate root.
/// </summary>
/// <typeparam name="TDomainEvent">The concrete domain event type.</typeparam>
public interface IDomainEventHandler<in TDomainEvent>
    where TDomainEvent : IDomainEvent
{
    /// <summary>
    /// Handles the domain event asynchronously.
    /// </summary>
    /// <param name="domainEvent">The domain event instance.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task HandleAsync(TDomainEvent domainEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Dispatches raised domain events to all registered <see cref="IDomainEventHandler{TDomainEvent}"/> implementations.
/// </summary>
public interface IDomainEventDispatcher
{
    /// <summary>
    /// Dispatches the specified sequence of domain events in order.
    /// </summary>
    /// <param name="domainEvents">The domain events to dispatch.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A task representing the asynchronous dispatch operation.</returns>
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}
