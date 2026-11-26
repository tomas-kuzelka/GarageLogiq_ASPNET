using System.Collections.Concurrent;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Domain.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace GarageLogiq.Infrastructure.Messaging;

/// <summary>
/// Dispatches raised domain events in-process to all registered <see cref="IDomainEventHandler{TDomainEvent}"/> implementations
/// within the current dependency injection scope.
/// </summary>
public sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, HandlerWrapper> HandlerWrappers = new();

    /// <inheritdoc />
    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        foreach (IDomainEvent domainEvent in domainEvents)
        {
            Type eventType = domainEvent.GetType();
            HandlerWrapper wrapper = HandlerWrappers.GetOrAdd(
                eventType,
                static type =>
                {
                    Type wrapperType = typeof(HandlerWrapper<>).MakeGenericType(type);
                    return (HandlerWrapper)Activator.CreateInstance(wrapperType)!;
                });

            await wrapper.HandleAsync(serviceProvider, domainEvent, cancellationToken);
        }
    }

    private abstract class HandlerWrapper
    {
        public abstract Task HandleAsync(
            IServiceProvider serviceProvider,
            IDomainEvent domainEvent,
            CancellationToken cancellationToken);
    }

    private sealed class HandlerWrapper<TDomainEvent> : HandlerWrapper
        where TDomainEvent : IDomainEvent
    {
        public override async Task HandleAsync(
            IServiceProvider serviceProvider,
            IDomainEvent domainEvent,
            CancellationToken cancellationToken)
        {
            IEnumerable<IDomainEventHandler<TDomainEvent>> handlers =
                serviceProvider.GetServices<IDomainEventHandler<TDomainEvent>>();

            var typedEvent = (TDomainEvent)domainEvent;
            foreach (IDomainEventHandler<TDomainEvent> handler in handlers)
            {
                await handler.HandleAsync(typedEvent, cancellationToken);
            }
        }
    }
}
