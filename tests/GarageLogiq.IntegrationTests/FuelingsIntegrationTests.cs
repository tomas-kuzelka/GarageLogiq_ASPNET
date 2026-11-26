using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GarageLogiq.Api.Endpoints;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.ConfirmEmail;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Auth.Register;
using GarageLogiq.Application.Features.Fuelings;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Application.Features.Vehicles.CreateVehicle;
using GarageLogiq.IntegrationTests.Infrastructure;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class FuelingsIntegrationTests(IntegrationTestWebAppFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task FuelingWorkflow_FullToFull_ForeignCurrency_BackdatedInsert_AndDeleteSync_ShouldWorkEndToEnd()
    {
        using HttpClient client = await CreateAuthenticatedClientAsync("driver@garagelogiq.cz", "Marek Řidič");

        // Create a CZK-denominated Petrol + LPG bi-fuel Octavia
        HttpResponseMessage vehicleResp = await client.PostAsJsonAsync(
            "/api/v1/vehicles",
            new CreateVehicleCommand(
                Name: "Octavia Combi LPG",
                Make: "Škoda",
                Model: "Octavia III",
                ManufactureYear: 2019,
                PrimaryFuelType: "Petrol",
                SecondaryFuelType: "Lpg",
                BaseCurrency: "CZK",
                InitialOdometerKm: 100_000));

        VehicleDetailResponse vehicle = (await vehicleResp.Content.ReadFromJsonAsync<VehicleDetailResponse>())!;
        DateTimeOffset t0 = new(2026, 8, 1, 10, 0, 0, TimeSpan.Zero);

        // 1. Baseline full tank @ 100,000 km -> Consumption is null
        HttpResponseMessage f1Resp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: t0,
                OdometerKm: 100_000,
                FuelType: "Petrol",
                Quantity: 45.0m,
                OriginalAmount: 1710.00m,
                IsFullTank: true,
                StationName: "Orlen Praha"));

        f1Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        FuelingResponse f1 = (await f1Resp.Content.ReadFromJsonAsync<FuelingResponse>())!;
        f1.ConsumptionPer100Km.ShouldBeNull();

        // 2. Foreign currency EUR without BaseAmount must fail with 400 Bad Request
        using HttpResponseMessage invalidEurResp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: t0.AddDays(5),
                OdometerKm: 100_500,
                FuelType: "Petrol",
                Quantity: 20.0m,
                OriginalAmount: 34.00m,
                OriginalCurrency: "EUR",
                BaseAmount: null,
                IsFullTank: false));
        invalidEurResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // 3. Full tank @ 101,000 km (50 L) -> initially 50 / 1000 * 100 = 5.00 L/100km
        HttpResponseMessage f3Resp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: t0.AddDays(10),
                OdometerKm: 101_000,
                FuelType: "Petrol",
                Quantity: 50.0m,
                OriginalAmount: 1900.00m,
                IsFullTank: true,
                StationName: "MOL Brno"));

        f3Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        FuelingResponse f3Initial = (await f3Resp.Content.ReadFromJsonAsync<FuelingResponse>())!;
        f3Initial.ConsumptionPer100Km.ShouldBe(5.00m);

        // 4. Backdated partial foreign-currency receipt found in glovebox!
        //    Logged at t0 + 5 days @ 100,450 km (15 L paid in EUR: 25.50 EUR = 642.60 CZK, IsFullTank = false)
        //    Must automatically recalculate f3 consumption to (15 + 50) / 1000 * 100 = 6.50 L/100km!
        HttpResponseMessage f2BackdatedResp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: t0.AddDays(5),
                OdometerKm: 100_450,
                FuelType: "Petrol",
                Quantity: 15.0m,
                OriginalAmount: 25.50m,
                OriginalCurrency: "EUR",
                BaseAmount: 642.60m,
                IsFullTank: false,
                StationName: "OMV Wien"));

        f2BackdatedResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        FuelingResponse? f3Reloaded = await client.GetFromJsonAsync<FuelingResponse>(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings/{f3Initial.Id}");
        f3Reloaded.ShouldNotBeNull();
        f3Reloaded.ConsumptionPer100Km.ShouldBe(6.50m);

        // 5. Chronologically inconsistent backdated entry (t0 + 2 days with 100,600 km > f2's 100,450 km at t0 + 5 days) -> 422
        using HttpResponseMessage timelineViolation = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: t0.AddDays(2),
                OdometerKm: 100_600,
                FuelType: "Petrol",
                Quantity: 10.0m,
                OriginalAmount: 380.00m));
        timelineViolation.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // 6. Vehicle CurrentOdometerKm was automatically advanced to 101,000;
        //    deleting f3 (101,000 km) syncs CurrentOdometerKm down to 100,450 km!
        VehicleDetailResponse? afterInsertVehicle = await client.GetFromJsonAsync<VehicleDetailResponse>(
            $"/api/v1/vehicles/{vehicle.Id}");
        afterInsertVehicle!.CurrentOdometerKm.ShouldBe(101_000);

        using HttpResponseMessage deleteF3 = await client.DeleteAsync(
            new Uri($"/api/v1/vehicles/{vehicle.Id}/fuelings/{f3Initial.Id}", UriKind.Relative));
        deleteF3.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        VehicleDetailResponse? afterDeleteVehicle = await client.GetFromJsonAsync<VehicleDetailResponse>(
            $"/api/v1/vehicles/{vehicle.Id}");
        afterDeleteVehicle!.CurrentOdometerKm.ShouldBe(100_450);

        PagedList<FuelingResponse>? history = await client.GetFromJsonAsync<PagedList<FuelingResponse>>(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings?fuelType=Petrol");
        history!.TotalCount.ShouldBe(2);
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
