using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GarageLogiq.Api.Endpoints;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.ConfirmEmail;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Auth.Register;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Application.Features.Vehicles.CreateVehicle;
using GarageLogiq.IntegrationTests.Infrastructure;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class VehiclesIntegrationTests(IntegrationTestWebAppFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task VehicleLifecycle_CreateListSearchOdometerArchiveAndDelete_ShouldWorkEndToEnd()
    {
        using HttpClient ownerClient = await CreateAuthenticatedClientAsync("alice@garagelogiq.cz", "Alice Nováková");

        // 1. Create dual-fuel PHEV vehicle
        var createCmd = new CreateVehicleCommand(
            Name: "Rodinný Kodiaq iV",
            Make: "Škoda",
            Model: "Kodiaq iV",
            ManufactureYear: 2025,
            PrimaryFuelType: "Petrol",
            SecondaryFuelType: "Electric",
            BaseCurrency: "czk",
            InitialOdometerKm: 12_500,
            LicensePlate: "6ab 9876",
            Vin: "tmbjw7np6p7099999",
            Notes: "Služební i soukromý provoz");

        using HttpResponseMessage createResp = await ownerClient.PostAsJsonAsync("/api/v1/vehicles", createCmd);
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        VehicleDetailResponse? created = await createResp.Content.ReadFromJsonAsync<VehicleDetailResponse>();
        created.ShouldNotBeNull();
        created.LicensePlate.ShouldBe("6AB 9876");
        created.Vin.ShouldBe("TMBJW7NP6P7099999");
        created.BaseCurrency.ShouldBe("CZK");
        created.SecondaryFuelType.ShouldBe("Electric");
        created.CurrentOdometerKm.ShouldBe(12_500);

        // 2. Duplicate VIN for the same owner must return 409 Conflict
        using HttpResponseMessage duplicateResp = await ownerClient.PostAsJsonAsync("/api/v1/vehicles", createCmd);
        duplicateResp.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // 3. Advance odometer & verify decreasing odometer returns 422
        using HttpResponseMessage advanceResp = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/vehicles/{created.Id}/odometer",
            new UpdateVehicleOdometerRequest(14_200));
        advanceResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using HttpResponseMessage decreaseResp = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/vehicles/{created.Id}/odometer",
            new UpdateVehicleOdometerRequest(13_900));
        decreaseResp.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // 4. Search by license plate substring
        PagedList<VehicleSummaryResponse>? searchPage = await ownerClient.GetFromJsonAsync<PagedList<VehicleSummaryResponse>>(
            "/api/v1/vehicles?search=9876");
        searchPage.ShouldNotBeNull();
        searchPage.TotalCount.ShouldBe(1);
        searchPage.Items.Single().CurrentOdometerKm.ShouldBe(14_200);

        // 5. Archive vehicle -> hidden from default active list, visible with includeArchived=true
        using HttpResponseMessage archiveResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/vehicles/{created.Id}/archive",
            new SetVehicleArchiveRequest(IsArchived: true));
        archiveResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        PagedList<VehicleSummaryResponse>? activeOnly = await ownerClient.GetFromJsonAsync<PagedList<VehicleSummaryResponse>>(
            "/api/v1/vehicles");
        activeOnly!.TotalCount.ShouldBe(0);

        PagedList<VehicleSummaryResponse>? withArchived = await ownerClient.GetFromJsonAsync<PagedList<VehicleSummaryResponse>>(
            "/api/v1/vehicles?includeArchived=true");
        withArchived!.TotalCount.ShouldBe(1);
        withArchived.Items.Single().IsArchived.ShouldBeTrue();

        // Archived vehicle rejects updates with 422 UnprocessableEntity
        using HttpResponseMessage updateWhileArchived = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/vehicles/{created.Id}/odometer",
            new UpdateVehicleOdometerRequest(15_000));
        updateWhileArchived.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // 6. Permanent delete removes vehicle completely
        using HttpResponseMessage deleteResp = await ownerClient.DeleteAsync(
            new Uri($"/api/v1/vehicles/{created.Id}", UriKind.Relative));
        deleteResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using HttpResponseMessage getDeleted = await ownerClient.GetAsync(
            new Uri($"/api/v1/vehicles/{created.Id}", UriKind.Relative));
        getDeleted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task VehicleIsolation_OtherUserMustReceive404NotFound_AndCanRegisterSameVinInOwnGarage()
    {
        using HttpClient userAClient = await CreateAuthenticatedClientAsync("owner.a@garagelogiq.cz", "Vlastník A");
        using HttpClient userBClient = await CreateAuthenticatedClientAsync("owner.b@garagelogiq.cz", "Vlastník B");

        var createCmd = new CreateVehicleCommand(
            Name: "Mazda MX-5",
            Make: "Mazda",
            Model: "MX-5 ND",
            ManufactureYear: 2022,
            PrimaryFuelType: "Petrol",
            SecondaryFuelType: null,
            BaseCurrency: "CZK",
            InitialOdometerKm: 18_000,
            LicensePlate: "1AA 1111",
            Vin: "JMZND6EA600123456");

        HttpResponseMessage createAResp = await userAClient.PostAsJsonAsync("/api/v1/vehicles", createCmd);
        VehicleDetailResponse vehicleA = (await createAResp.Content.ReadFromJsonAsync<VehicleDetailResponse>())!;

        // User B cannot read, update, advance odometer, archive, or delete User A's vehicle (all return 404 anti-IDOR)
        (await userBClient.GetAsync(new Uri($"/api/v1/vehicles/{vehicleA.Id}", UriKind.Relative)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await userBClient.PatchAsJsonAsync(
                $"/api/v1/vehicles/{vehicleA.Id}/odometer",
                new UpdateVehicleOdometerRequest(20_000)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await userBClient.DeleteAsync(new Uri($"/api/v1/vehicles/{vehicleA.Id}", UriKind.Relative)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // User B CAN register a vehicle with the same VIN in their own independent garage (e.g. second-hand sale)
        using HttpResponseMessage createBResp = await userBClient.PostAsJsonAsync("/api/v1/vehicles", createCmd);
        createBResp.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string fullName)
    {
        HttpClient client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserCommand(email, "SecurePass123", fullName));

        string confirmationToken = factory.EmailSender.GetLatestConfirmationToken(email)!;
        await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new ConfirmEmailCommand(confirmationToken));

        using HttpResponseMessage loginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginUserCommand(email, "SecurePass123"));

        AuthTokensResponse tokens = (await loginResp.Content.ReadFromJsonAsync<AuthTokensResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }
}
