using System.Collections.Concurrent;
using System.Data.Common;
using GarageLogiq.Application.Abstractions.Notifications;
using GarageLogiq.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Respawn;
using Xunit;

namespace GarageLogiq.IntegrationTests.Infrastructure;

public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, string> _confirmationTokens = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _passwordResetTokens = new(StringComparer.OrdinalIgnoreCase);

    public Task SendEmailConfirmationAsync(
        string recipientEmail,
        string fullName,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        _confirmationTokens[recipientEmail] = rawToken;
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(
        string recipientEmail,
        string fullName,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        _passwordResetTokens[recipientEmail] = rawToken;
        return Task.CompletedTask;
    }

    public string? GetLatestConfirmationToken(string email) =>
        _confirmationTokens.TryGetValue(email, out string? token) ? token : null;

    public string? GetLatestPasswordResetToken(string email) =>
        _passwordResetTokens.TryGetValue(email, out string? token) ? token : null;

    public void Clear()
    {
        _confirmationTokens.Clear();
        _passwordResetTokens.Clear();
    }
}

public sealed class IntegrationTestWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string AdminConnectionString =
        "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=admin";

    private const string TestDatabaseName = "garagelogiq_test";

    private const string TestConnectionString =
        $"Host=localhost;Port=5432;Database={TestDatabaseName};Username=postgres;Password=admin";

    private const string TestJwtSigningKey =
        "integration-test-jwt-hmac-sha256-secret-key-minimum-32-chars-2026!";

    private DbConnection? _dbConnection;
    private Respawner? _respawner;

    public string StorageRootPath { get; } =
        Path.Combine(Path.GetTempPath(), $"garagelogiq-tests-{Guid.NewGuid():N}");

    public CapturingEmailSender EmailSender { get; } = new();

    public async Task InitializeAsync()
    {
        await EnsureTestDatabaseExistsAsync();

        using IServiceScope scope = Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await dbContext.Database.MigrateAsync();

        _dbConnection = new NpgsqlConnection(TestConnectionString);
        await _dbConnection.OpenAsync();
        await TryInitializeRespawnerAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        EmailSender.Clear();

        if (Directory.Exists(StorageRootPath))
        {
            Directory.Delete(StorageRootPath, recursive: true);
        }

        Directory.CreateDirectory(StorageRootPath);

        if (_dbConnection is null)
        {
            return;
        }

        if (_respawner is null)
        {
            await TryInitializeRespawnerAsync();
        }

        if (_respawner is not null)
        {
            await _respawner.ResetAsync(_dbConnection);
        }
    }

    public new async Task DisposeAsync()
    {
        if (_dbConnection is not null)
        {
            await _dbConnection.DisposeAsync();
        }

        if (Directory.Exists(StorageRootPath))
        {
            Directory.Delete(StorageRootPath, recursive: true);
        }

        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Database", TestConnectionString);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "false");
        builder.UseSetting("Database:SeedDevelopmentData", "false");
        builder.UseSetting("Auth:JwtSigningKey", TestJwtSigningKey);
        builder.UseSetting("RateLimiting:AuthPermitLimitPerMinute", "1000");
        builder.UseSetting("Storage:RootPath", StorageRootPath);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);
        });
    }

    private static async Task EnsureTestDatabaseExistsAsync()
    {
        await using var adminConnection = new NpgsqlConnection(AdminConnectionString);
        await adminConnection.OpenAsync();

        await using var checkCmd = new NpgsqlCommand(
            "SELECT 1 FROM pg_database WHERE datname = @name;",
            adminConnection);
        checkCmd.Parameters.AddWithValue("name", TestDatabaseName);

        object? exists = await checkCmd.ExecuteScalarAsync();
        if (exists is null)
        {
            await using var createCmd = new NpgsqlCommand(
                $"CREATE DATABASE {TestDatabaseName};",
                adminConnection);
            await createCmd.ExecuteNonQueryAsync();
        }
    }

    private async Task TryInitializeRespawnerAsync()
    {
        if (_dbConnection is null)
        {
            return;
        }

        try
        {
            _respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                SchemasToInclude = ["public"],
                TablesToIgnore = ["__EFMigrationsHistory"]
            });
        }
        catch (InvalidOperationException)
        {
            _respawner = null;
        }
    }
}

[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<IntegrationTestWebAppFactory>
{
    public const string Name = "IntegrationTests";
}
