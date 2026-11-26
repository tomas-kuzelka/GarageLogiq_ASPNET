namespace GarageLogiq.Application.Abstractions.Data;

/// <summary>
/// Represents the transactional unit of work boundary for persisting aggregate changes.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Persists all pending changes within the current unit of work to the underlying database.
    /// </summary>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The number of state entries written to the database.</returns>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
