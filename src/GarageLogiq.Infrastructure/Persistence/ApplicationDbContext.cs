using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Domain.Attachments;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Users;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence;

/// <summary>
/// Primary Entity Framework Core database context for PostgreSQL persistence and unit-of-work coordination.
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IUnitOfWork
{
    /// <summary>Gets the users set.</summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>Gets the refresh tokens set.</summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>Gets the single-use user action tokens set.</summary>
    public DbSet<UserActionToken> UserActionTokens => Set<UserActionToken>();

    /// <summary>Gets the vehicles set.</summary>
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    /// <summary>Gets the fueling and EV charging records set.</summary>
    public DbSet<FuelingRecord> FuelingRecords => Set<FuelingRecord>();

    /// <summary>Gets the maintenance and service records set.</summary>
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();

    /// <summary>Gets the itemized maintenance parts and labor entries set.</summary>
    public DbSet<MaintenanceItem> MaintenanceItems => Set<MaintenanceItem>();

    /// <summary>Gets the scheduled one-time and recurring maintenance reminders set.</summary>
    public DbSet<MaintenanceReminder> MaintenanceReminders => Set<MaintenanceReminder>();

    /// <summary>Gets the binary file attachment metadata records set.</summary>
    public DbSet<Attachment> Attachments => Set<Attachment>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
