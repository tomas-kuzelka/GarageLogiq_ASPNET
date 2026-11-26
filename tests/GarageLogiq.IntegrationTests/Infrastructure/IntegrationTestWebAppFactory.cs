using System.Data.Common;
using GarageLogiq.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using Xunit;

namespace GarageLogiq.IntegrationTests.Infrastructure;

public sealed class IntegrationTestWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string AdminConnectionString =
        "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=admin";

    private const string TestDatabaseName = "garagelogiq_test";

    private const string TestConnectionString =
        $"Host=localhost;Port=5432;Database={TestDatabaseName};Username=postgres;Password=admin";

    private DbConnection? _dbConnection;
    private Respawner? _respawner;

    public async Task InitializeAsync()
    {
        await EnsureTestDatabaseExistsAsync();

        using IServiceScope scope = Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if ((await dbContext.Database.GetPendingMigrationsAsync()).Any())
        {
            await dbContext.Database.MigrateAsync();
        }
        else
        {
            await dbContext.Database.EnsureCreatedAsync();
        }

        _dbConnection = new NpgsqlConnection(TestConnectionString);
        await _dbConnection.OpenAsync();
        await TryInitializeRespawnerAsync();
    }

    public async Task ResetDatabaseAsync()
    {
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

        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Database", TestConnectionString);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "false");
        builder.UseSetting("Database:SeedDevelopmentData", "false");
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
            // Expected prior to Phase 3 when the public schema does not contain user tables yet.
            _respawner = null;
        }
    }
}

[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<IntegrationTestWebAppFactory>
{
    public const string Name = "IntegrationTests";
}
