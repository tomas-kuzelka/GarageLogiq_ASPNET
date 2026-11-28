using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Stats;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Infrastructure.Persistence;
using GarageLogiq.Infrastructure.Persistence.Seeding;
using GarageLogiq.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class ApiSmokeTests(IntegrationTestWebAppFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetLiveness_ShouldReturn200Ok()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/health/live", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetReadiness_WithLocalPostgreSql_ShouldReturn200Ok()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetOpenApiDocument_InDevelopment_ShouldReturnValidJsonSchema()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldContain("\"openapi\"");
    }

    [Fact]
    public async Task DatabaseInitializer_SeedSampleData_ShouldBeIdempotent_AndAllowDemoUserLoginAndStats()
    {
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            IPasswordHasher hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            TimeProvider timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            ILogger logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SeedTest");

            await DatabaseInitializer.SeedSampleDataIfEmptyAsync(db, hasher, timeProvider, logger);
            // Calling a second time must be a safe no-op
            await DatabaseInitializer.SeedSampleDataIfEmptyAsync(db, hasher, timeProvider, logger);
        }

        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage loginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginUserCommand("demo@garagelogiq.cz", "DemoPass123!"));

        loginResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthTokensResponse tokens = (await loginResp.Content.ReadFromJsonAsync<AuthTokensResponse>())!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        PagedList<VehicleSummaryResponse>? vehicles = await client.GetFromJsonAsync<PagedList<VehicleSummaryResponse>>(
            "/api/v1/vehicles");
        vehicles.ShouldNotBeNull();
        vehicles.TotalCount.ShouldBe(2);

        Guid octaviaId = vehicles.Items.Single(v => v.Model.Contains("Octavia", StringComparison.Ordinal)).Id;
        VehicleStatsResponse? stats = await client.GetFromJsonAsync<VehicleStatsResponse>(
            $"/api/v1/vehicles/{octaviaId}/stats");

        stats.ShouldNotBeNull();
        stats.FuelingRecordCount.ShouldBe(4);
        stats.MaintenanceRecordCount.ShouldBe(2);
        stats.RemindersOverview.ActiveCount.ShouldBe(3);
    }
}
