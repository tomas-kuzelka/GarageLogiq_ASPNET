using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GarageLogiq.Infrastructure.Persistence.Interceptors;

/// <summary>
/// EF Core interceptor that collects buffered domain events from <see cref="IHasDomainEvents"/> aggregates
/// and dispatches them after database changes have been successfully committed.
/// </summary>
/// <remarks>
/// Dispatching occurs in <see cref="SavedChangesAsync"/> so external side effects (such as deleting physical
/// attachment files from <c>IFileStorage</c>) execute only after the database transaction succeeds.
/// </remarks>
public sealed class DomainEventsInterceptor(IDomainEventDispatcher domainEventDispatcher) : SaveChangesInterceptor
{
    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (eventData.Context is not null)
        {
            await DispatchDomainEventsAsync(eventData.Context, cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private async Task DispatchDomainEventsAsync(DbContext context, CancellationToken cancellationToken)
    {
        IHasDomainEvents[] aggregatesWithEvents = context.ChangeTracker
            .Entries<IHasDomainEvents>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .ToArray();

        if (aggregatesWithEvents.Length == 0)
        {
            return;
        }

        List<IDomainEvent> domainEvents = aggregatesWithEvents
            .SelectMany(a => a.DomainEvents)
            .ToList();

        foreach (IHasDomainEvents aggregate in aggregatesWithEvents)
        {
            aggregate.ClearDomainEvents();
        }

        await domainEventDispatcher.DispatchAsync(domainEvents, cancellationToken);
    }
}
