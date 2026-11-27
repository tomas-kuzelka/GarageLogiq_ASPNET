using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GarageLogiq.Api.Endpoints;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.ConfirmEmail;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Auth.Register;
using GarageLogiq.Application.Features.Maintenance;
using GarageLogiq.Application.Features.Reminders;
using GarageLogiq.Application.Features.Stats;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Application.Features.Vehicles.CreateVehicle;
using GarageLogiq.IntegrationTests.Infrastructure;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class RemindersAndStatsIntegrationTests(IntegrationTestWebAppFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RemindersRecurrenceViaMaintenance_AndVehicleTcoStats_ShouldWorkEndToEnd()
    {
        using HttpClient client = await CreateAuthenticatedClientAsync("stats@garagelogiq.cz", "Martin Analytik");

        // 1. Create vehicle starting at 50,000 km in CZK
        HttpResponseMessage vehicleResp = await client.PostAsJsonAsync(
            "/api/v1/vehicles",
            new CreateVehicleCommand(
                Name: "Superb Combi TDI",
                Make: "Škoda",
                Model: "Superb III",
                ManufactureYear: 2021,
                PrimaryFuelType: "Diesel",
                SecondaryFuelType: null,
                BaseCurrency: "CZK",
                InitialOdometerKm: 50_000));

        VehicleDetailResponse vehicle = (await vehicleResp.Content.ReadFromJsonAsync<VehicleDetailResponse>())!;

        // 2. Schedule 3 reminders:
        //    - Overdue brake fluid reminder (due at 49,500 km <= current 50,000 km)
        //    - DueSoon STK reminder (due at 50,600 km, within 1,000 km warning window)
        //    - Recurring OilChange reminder (due at 65,000 km, recurring every 15,000 km / 12 months)
        await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/reminders",
            new SaveReminderRequest(
                Title: "Brzdová kapalina",
                Category: "Brakes",
                DueAtOdometerKm: 49_500));

        await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/reminders",
            new SaveReminderRequest(
                Title: "STK prohlídka",
                Category: "InspectionStk",
                DueAtOdometerKm: 50_600));

        HttpResponseMessage oilReminderResp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/reminders",
            new SaveReminderRequest(
                Title: "Pravidelná výměna oleje",
                Category: "OilChange",
                DueAtOdometerKm: 65_000,
                DueOnDate: new DateOnly(2027, 6, 1),
                IntervalKilometers: 15_000,
                IntervalMonths: 12));

        ReminderResponse oilReminder = (await oilReminderResp.Content.ReadFromJsonAsync<ReminderResponse>())!;

        // Verify urgency ordering: Overdue -> DueSoon -> Upcoming
        IReadOnlyList<ReminderResponse>? orderedReminders =
            await client.GetFromJsonAsync<IReadOnlyList<ReminderResponse>>(
                $"/api/v1/vehicles/{vehicle.Id}/reminders");

        orderedReminders.ShouldNotBeNull();
        orderedReminders.Count.ShouldBe(3);
        orderedReminders[0].Status.ShouldBe("Overdue");
        orderedReminders[1].Status.ShouldBe("DueSoon");
        orderedReminders[2].Status.ShouldBe("Upcoming");

        // 3. Log fueling chain (50,000 km baseline -> 51,000 km full tank: 60 L => 6.00 L/100km)
        await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: new DateTimeOffset(2025, 12, 15, 10, 0, 0, TimeSpan.Zero),
                OdometerKm: 50_000,
                FuelType: "Diesel",
                Quantity: 55m,
                OriginalAmount: 2000m,
                IsFullTank: true));

        await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: new DateTimeOffset(2026, 2, 10, 10, 0, 0, TimeSpan.Zero),
                OdometerKm: 51_000,
                FuelType: "Diesel",
                Quantity: 60m,
                OriginalAmount: 100m,
                OriginalCurrency: "EUR",
                BaseAmount: 2500m,
                IsFullTank: true));

        // 4. Log maintenance on 2026-06-01 @ 52,000 km linked via CompletedReminderId to the recurring OilChange reminder!
        //    Total tracked distance becomes 52,000 - 50,000 = 2,000 km.
        HttpResponseMessage maintResp = await client.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/maintenance",
            new CreateMaintenanceRequest(
                PerformedOn: new DateOnly(2026, 6, 1),
                OdometerKm: 52_000,
                Category: "OilChange",
                Title: "Výměna oleje před dovolenou",
                OriginalAmount: 3500m,
                CompletedReminderId: oilReminder.Id));

        maintResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Verify the old oil reminder is Completed AND a new active recurring reminder was scheduled @ 67,000 km / 2027-06-01!
        IReadOnlyList<ReminderResponse>? allReminders =
            await client.GetFromJsonAsync<IReadOnlyList<ReminderResponse>>(
                $"/api/v1/vehicles/{vehicle.Id}/reminders?includeCompleted=true");

        allReminders.ShouldNotBeNull();
        allReminders.Count.ShouldBe(4);
        allReminders.ShouldContain(r => r.Id == oilReminder.Id && r.IsCompleted && r.CompletedAtOdometerKm == 52_000);
        allReminders.ShouldContain(r =>
            !r.IsCompleted &&
            r.Title == "Pravidelná výměna oleje" &&
            r.DueAtOdometerKm == 67_000 &&
            r.DueOnDate == new DateOnly(2027, 6, 1));

        // 5. Query /stats and verify TCO, cost per km, fuel consumption, category share, yearly breakdown, and reminder counts!
        //    At 52,000 km, both Brake (49,500 km) and STK (50,600 km) are now Overdue, and the new Oil reminder (67,000 km) is Upcoming!
        VehicleStatsResponse? stats = await client.GetFromJsonAsync<VehicleStatsResponse>(
            $"/api/v1/vehicles/{vehicle.Id}/stats");

        stats.ShouldNotBeNull();
        stats.BaseCurrency.ShouldBe("CZK");
        stats.TrackedDistanceKm.ShouldBe(2_000);
        stats.TotalFuelingCost.ShouldBe(4_500m); // 2000 + 2500 CZK
        stats.TotalMaintenanceCost.ShouldBe(3_500m);
        stats.TotalOperatingCost.ShouldBe(8_000m);
        stats.TotalCostPerKilometer.ShouldBe(4.00m); // 8000 / 2000 km

        FuelTypeStatsResponse dieselStats = stats.FuelByType.Single();
        dieselStats.FuelType.ShouldBe("Diesel");
        dieselStats.TotalQuantity.ShouldBe(115m);
        dieselStats.AverageConsumptionPer100Km.ShouldBe(6.00m);

        stats.MaintenanceByCategory.Single().SharePercentage.ShouldBe(100.00m);
        stats.YearlyCosts.Count.ShouldBe(2); // 2025 (2000 CZK) and 2026 (6000 CZK)
        stats.YearlyCosts[0].Year.ShouldBe(2025);
        stats.YearlyCosts[0].TotalBaseCost.ShouldBe(2_000m);
        stats.YearlyCosts[1].Year.ShouldBe(2026);
        stats.YearlyCosts[1].TotalBaseCost.ShouldBe(6_000m);

        stats.RemindersOverview.ActiveCount.ShouldBe(3);
        stats.RemindersOverview.OverdueCount.ShouldBe(2);
        stats.RemindersOverview.UpcomingCount.ShouldBe(1);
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
