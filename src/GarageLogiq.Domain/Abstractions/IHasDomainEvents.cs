namespace GarageLogiq.Domain.Abstractions;

/// <summary>
/// Exposes buffered domain events collected by an aggregate root prior to persistence.
/// </summary>
public interface IHasDomainEvents
{
    /// <summary>
    /// Gets the read-only collection of domain events raised during the current unit of work.
    /// </summary>
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    /// <summary>
    /// Clears all buffered domain events after they have been dispatched.
    /// </summary>
    void ClearDomainEvents();
}
