using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Authorization;
using GarageLogiq.Application.Abstractions.Data;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Notifications;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Abstractions.Storage;
using GarageLogiq.Infrastructure.Authentication;
using GarageLogiq.Infrastructure.Authorization;
using GarageLogiq.Infrastructure.Configuration;
using GarageLogiq.Infrastructure.Messaging;
using GarageLogiq.Infrastructure.Notifications;
using GarageLogiq.Infrastructure.Persistence;
using GarageLogiq.Infrastructure.Persistence.Interceptors;
using GarageLogiq.Infrastructure.Persistence.Repositories;
using GarageLogiq.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace GarageLogiq.Infrastructure;

/// <summary>
/// Provides dependency injection registration methods for Infrastructure layer services,
/// including PostgreSQL persistence, authentication cryptography, email dispatching, and health checks.
/// </summary>
public static class DependencyInjection
{
    private const string DatabaseConnectionStringName = "Database";

    /// <summary>
    /// Registers Infrastructure services and configures EF Core with PostgreSQL and <c>snake_case</c> naming.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configuration">The application configuration root.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IAuthPolicySettings, AuthPolicySettingsAdapter>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenProvider, TokenProvider>();
        services.AddSingleton<IFileStorage, LocalDiskFileStorage>();
        services.AddScoped<IEmailSender, DevelopmentLogEmailSender>();

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<DomainEventsInterceptor>();

        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            string connectionString = sp.GetRequiredService<IConfiguration>()
                .GetConnectionString(DatabaseConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{DatabaseConnectionStringName}' is not configured.");

            DatabaseOptions dbOptions = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value;

            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                npgsql.CommandTimeout(dbOptions.CommandTimeoutSeconds);
            });

            options.UseSnakeCaseNamingConvention();
            options.EnableSensitiveDataLogging(dbOptions.EnableSensitiveDataLogging);
            options.AddInterceptors(
                sp.GetRequiredService<AuditableEntityInterceptor>(),
                sp.GetRequiredService<DomainEventsInterceptor>());
        });

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<IVehicleAccessService, VehicleAccessService>();
        services.AddScoped<IFuelingRepository, FuelingRepository>();
        services.AddScoped<IMaintenanceRepository, MaintenanceRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<IAttachmentRepository, AttachmentRepository>();
        services.AddScoped<IVehicleStatsQueryService, VehicleStatsQueryService>();
        services.AddScoped<IOdometerTimelineService, OdometerTimelineService>();

        services.AddHealthChecks()
            .AddNpgSql(
                sp => sp.GetRequiredService<IConfiguration>().GetConnectionString(DatabaseConnectionStringName)
                      ?? string.Empty,
                name: "postgresql",
                tags: ["ready"]);

        return services;
    }
}
