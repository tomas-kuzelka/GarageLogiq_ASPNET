using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GarageLogiq.Infrastructure.Persistence.Interceptors;

/// <summary>
/// EF Core interceptor that harvests buffered domain events from <see cref="IHasDomainEvents"/> aggregates
/// prior to commit (including <see cref="EntityState.Deleted"/> aggregates before they are detached)
/// and dispatches them strictly after database changes succeed.
/// </summary>
public sealed class DomainEventsInterceptor(IDomainEventDispatcher domainEventDispatcher) : SaveChangesInterceptor
{
    private readonly List<IDomainEvent> _pendingEvents = [];

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        CollectDomainEvents(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        CollectDomainEvents(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        if (_pendingEvents.Count > 0)
        {
            IDomainEvent[] eventsToDispatch = _pendingEvents.ToArray();
            _pendingEvents.Clear();
            await domainEventDispatcher.DispatchAsync(eventsToDispatch, cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _pendingEvents.Clear();
        base.SaveChangesFailed(eventData);
    }

    /// <inheritdoc />
    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        _pendingEvents.Clear();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void CollectDomainEvents(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        IHasDomainEvents[] aggregatesWithEvents = context.ChangeTracker
            .Entries<IHasDomainEvents>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .ToArray();

        if (aggregatesWithEvents.Length == 0)
        {
            return;
        }

        foreach (IHasDomainEvents aggregate in aggregatesWithEvents)
        {
            _pendingEvents.AddRange(aggregate.DomainEvents);
            aggregate.ClearDomainEvents();
        }
    }
}
