using System.ComponentModel.DataAnnotations;

namespace GarageLogiq.Infrastructure.Configuration;

/// <summary>
/// Strongly-typed configuration options governing PostgreSQL database connectivity and startup behavior.
/// </summary>
public sealed class DatabaseOptions
{
    /// <summary>
    /// Configuration section name in <c>appsettings.json</c>.
    /// </summary>
    public const string SectionName = "Database";

    /// <summary>
    /// Gets the maximum execution time in seconds for individual SQL commands.
    /// </summary>
    [Range(5, 300)]
    public int CommandTimeoutSeconds { get; init; } = 30;

    /// <summary>
    /// Gets a value indicating whether EF Core sensitive parameter values should be included in logs (Development only).
    /// </summary>
    public bool EnableSensitiveDataLogging { get; init; }

    /// <summary>
    /// Gets a value indicating whether pending EF Core migrations should be applied automatically at startup.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; init; }

    /// <summary>
    /// Gets a value indicating whether development sample data and the default admin user should be seeded at startup.
    /// </summary>
    public bool SeedDevelopmentData { get; init; }
}
