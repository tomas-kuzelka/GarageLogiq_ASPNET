using GarageLogiq.Application.Abstractions.Data;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence;

/// <summary>
/// Primary Entity Framework Core database context for PostgreSQL persistence and unit-of-work coordination.
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IUnitOfWork
{
    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
