namespace GarageLogiq.Domain.Abstractions;

/// <summary>
/// Defines audit timestamp tracking for entities persisted in the database.
/// </summary>
public interface IAuditableEntity
{
    /// <summary>
    /// Gets the UTC timestamp when the entity was originally created.
    /// </summary>
    DateTimeOffset CreatedAtUtc { get; }

    /// <summary>
    /// Gets the UTC timestamp when the entity was last modified, or <see langword="null"/> if never modified.
    /// </summary>
    DateTimeOffset? UpdatedAtUtc { get; }

    /// <summary>
    /// Sets the creation UTC timestamp. Intended to be invoked by persistence infrastructure.
    /// </summary>
    /// <param name="createdAtUtc">The creation timestamp in UTC.</param>
    void SetCreated(DateTimeOffset createdAtUtc);

    /// <summary>
    /// Sets the last modification UTC timestamp. Intended to be invoked by persistence infrastructure.
    /// </summary>
    /// <param name="updatedAtUtc">The modification timestamp in UTC.</param>
    void SetUpdated(DateTimeOffset updatedAtUtc);
}
