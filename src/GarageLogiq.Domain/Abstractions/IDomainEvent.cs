namespace GarageLogiq.Domain.Abstractions;

/// <summary>
/// Represents a domain event raised by an aggregate root when a significant state change occurs.
/// </summary>
public interface IDomainEvent
{
    /// <summary>
    /// Gets the unique time-ordered identifier (UUIDv7) of the domain event.
    /// </summary>
    Guid EventId { get; }

    /// <summary>
    /// Gets the UTC timestamp indicating when the domain event occurred.
    /// </summary>
    DateTimeOffset OccurredOnUtc { get; }
}

/// <summary>
/// Provides a base record implementation for domain events with automatic UUIDv7 identifier generation.
/// </summary>
/// <param name="EventId">The unique identifier of the event.</param>
/// <param name="OccurredOnUtc">The UTC timestamp when the event occurred.</param>
public abstract record DomainEventBase(Guid EventId, DateTimeOffset OccurredOnUtc) : IDomainEvent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DomainEventBase"/> class with a generated UUIDv7 identifier.
    /// </summary>
    /// <param name="occurredOnUtc">The UTC timestamp when the event occurred.</param>
    protected DomainEventBase(DateTimeOffset occurredOnUtc)
        : this(Guid.CreateVersion7(), occurredOnUtc)
    {
    }
}
