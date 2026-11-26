using System.Net;
using GarageLogiq.IntegrationTests.Infrastructure;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class ApiSmokeTests(IntegrationTestWebAppFactory factory)
{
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
}
