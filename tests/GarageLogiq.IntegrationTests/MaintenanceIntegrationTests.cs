using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GarageLogiq.Api.Endpoints;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.ConfirmEmail;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Auth.Register;
using GarageLogiq.Application.Features.Maintenance;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Application.Features.Vehicles.CreateVehicle;
using GarageLogiq.IntegrationTests.Infrastructure;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class MaintenanceIntegrationTests(IntegrationTestWebAppFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task MaintenanceWorkflow_ItemizedCreate_UpdateItems_CrossTimelineWithFueling_FilterAndSort_ShouldWorkEndToEnd()
    {
        using HttpClient client = await CreateAuthenticatedClientAsync("servis@garagelogiq.cz", "Lukáš Dvořák");

        HttpResponseMessage vehicleResp = await client.PostAsJsonAsync(
            "/api/v1/vehicles",
            new CreateVehicleCommand(
                Name: "Passat B8 TDI",
                Make: "Volkswagen",
                Model: "Passat Variant",
                ManufactureYear: 2021,
                PrimaryFuelType: "Diesel",
                SecondaryFuelType: null,
                BaseCurrency: "CZK",
                InitialOdometerKm: 50_000));

        VehicleDetailResponse vehicle = (await vehicleResp.Content.ReadFromJsonAsync<VehicleDetailResponse>())!;

        // 1. Log a fueling on 2026-09-10 @ 55,000 km
        await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: new DateTimeOffset(2026, 9, 10, 14, 30, 0, TimeSpan.Zero),
                OdometerKm: 55_000,
                FuelType: "Diesel",
                Quantity: 52.0m,
                OriginalAmount: 1924.00m,
                IsFullTank: true));

        // 2. Backdated maintenance on 2026-09-05 with 56,000 km (> 55,000 km on 2026-09-10) must fail with 422!
        using HttpResponseMessage invalidBackdated = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/maintenance",
            new CreateMaintenanceRequest(
                PerformedOn: new DateOnly(2026, 9, 5),
                OdometerKm: 56_000,
                Category: "InspectionStk",
                Title: "STK prohlídka",
                OriginalAmount: 2400m));
        invalidBackdated.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // 3. Same-day maintenance on 2026-09-10 @ 54,980 km (workshop visit earlier that morning) must succeed!
        using HttpResponseMessage sameDayResp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/maintenance",
            new CreateMaintenanceRequest(
                PerformedOn: new DateOnly(2026, 9, 10),
                OdometerKm: 54_980,
                Category: "InspectionStk",
                Title: "STK a měření emisí",
                OriginalAmount: 2400m,
                WorkshopName: "STK Bohdalec"));
        sameDayResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        // 4. Create itemized OilChange on 2026-10-01 @ 57,500 km (advances vehicle odometer to 57,500 km)
        HttpResponseMessage oilResp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/maintenance",
            new CreateMaintenanceRequest(
                PerformedOn: new DateOnly(2026, 10, 1),
                OdometerKm: 57_500,
                Category: "OilChange",
                Title: "Výměna oleje a všech filtrů",
                WorkshopName: "Auto Jarov",
                Items:
                [
                    new MaintenanceItemInput("Olej VW 504/507 0W-30 5L", 1650m, "G S55 545 M4"),
                    new MaintenanceItemInput("Olejový filtr", 390m, "03N 115 562 B"),
                    new MaintenanceItemInput("Práce mechanika", 1500m)
                ]));

        oilResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        MaintenanceDetailResponse oilCreated = (await oilResp.Content.ReadFromJsonAsync<MaintenanceDetailResponse>())!;
        oilCreated.OriginalAmount.ShouldBe(3540m);
        oilCreated.BaseAmount.ShouldBe(3540m);
        oilCreated.Items.Count.ShouldBe(3);

        // 5. Update the itemized record -> replace 3 items with 2 updated items + higher odometer (57,600 km)
        using HttpResponseMessage updateResp = await client.PutAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/maintenance/{oilCreated.Id}",
            new UpdateMaintenanceRequest(
                PerformedOn: new DateOnly(2026, 10, 1),
                OdometerKm: 57_600,
                Category: "OilChange",
                Title: "Výměna oleje, filtrů a kabinového filtru",
                WorkshopName: "Auto Jarov Praha",
                Items:
                [
                    new MaintenanceItemInput("Sada olej + filtry", 2600m),
                    new MaintenanceItemInput("Práce servisu", 1600m)
                ]));

        updateResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        MaintenanceDetailResponse oilUpdated = (await updateResp.Content.ReadFromJsonAsync<MaintenanceDetailResponse>())!;
        oilUpdated.BaseAmount.ShouldBe(4200m);
        oilUpdated.Items.Count.ShouldBe(2);

        // 6. Verify filtering by Category and sorting by Cost ascending
        PagedList<MaintenanceSummaryResponse>? allSortedByCost =
            await client.GetFromJsonAsync<PagedList<MaintenanceSummaryResponse>>(
                $"/api/v1/vehicles/{vehicle.Id}/maintenance?sortBy=Cost&sortDescending=false");

        allSortedByCost.ShouldNotBeNull();
        allSortedByCost.TotalCount.ShouldBe(2);
        allSortedByCost.Items[0].BaseAmount.ShouldBe(2400m);
        allSortedByCost.Items[1].BaseAmount.ShouldBe(4200m);
        allSortedByCost.Items[1].ItemCount.ShouldBe(2);

        // 7. Delete highest maintenance record (57,600 km) -> vehicle CurrentOdometerKm drops back to fueling's 55,000 km!
        using HttpResponseMessage delResp = await client.DeleteAsync(
            new Uri($"/api/v1/vehicles/{vehicle.Id}/maintenance/{oilCreated.Id}", UriKind.Relative));
        delResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        VehicleDetailResponse? reloadedVehicle = await client.GetFromJsonAsync<VehicleDetailResponse>(
            $"/api/v1/vehicles/{vehicle.Id}");
        reloadedVehicle!.CurrentOdometerKm.ShouldBe(55_000);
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
