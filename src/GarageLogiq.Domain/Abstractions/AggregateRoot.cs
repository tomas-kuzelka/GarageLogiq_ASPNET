namespace GarageLogiq.Domain.Abstractions;

/// <summary>
/// Base class for aggregate roots that enforce transactional consistency boundaries, raise domain events,
/// and track audit timestamps.
/// </summary>
/// <typeparam name="TId">The identifier type of the aggregate root.</typeparam>
public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents, IAuditableEntity
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="AggregateRoot{TId}"/> class for ORM materialization.
    /// </summary>
    protected AggregateRoot()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AggregateRoot{TId}"/> class with the specified identifier.
    /// </summary>
    /// <param name="id">The non-empty unique identifier of the aggregate root.</param>
    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    /// <inheritdoc />
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    /// <inheritdoc />
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <inheritdoc />
    public void ClearDomainEvents() => _domainEvents.Clear();

    void IAuditableEntity.SetCreated(DateTimeOffset createdAtUtc) => CreatedAtUtc = createdAtUtc;

    void IAuditableEntity.SetUpdated(DateTimeOffset updatedAtUtc) => UpdatedAtUtc = updatedAtUtc;

    /// <summary>
    /// Buffers a domain event to be dispatched when the aggregate root is persisted.
    /// </summary>
    /// <param name="domainEvent">The domain event to raise.</param>
    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }
}
