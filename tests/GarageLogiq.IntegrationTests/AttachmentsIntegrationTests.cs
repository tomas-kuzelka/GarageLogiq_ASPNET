using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GarageLogiq.Api.Endpoints;
using GarageLogiq.Application.Features.Attachments;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.ConfirmEmail;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Auth.Register;
using GarageLogiq.Application.Features.Fuelings;
using GarageLogiq.Application.Features.Maintenance;
using GarageLogiq.Application.Features.Vehicles;
using GarageLogiq.Application.Features.Vehicles.CreateVehicle;
using GarageLogiq.IntegrationTests.Infrastructure;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class AttachmentsIntegrationTests(IntegrationTestWebAppFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Attachments_UploadDownloadRejectFakePdf_AndCascadePhysicalCleanupViaDomainEvents_ShouldWorkEndToEnd()
    {
        using HttpClient ownerClient = await CreateAuthenticatedClientAsync("docs@garagelogiq.cz", "Eva Dokladová");
        using HttpClient strangerClient = await CreateAuthenticatedClientAsync("stranger@garagelogiq.cz", "Cizí Uživatel");

        HttpResponseMessage vehicleResp = await ownerClient.PostAsJsonAsync(
            "/api/v1/vehicles",
            new CreateVehicleCommand(
                Name: "Kamiq 1.5 TSI",
                Make: "Škoda",
                Model: "Kamiq",
                ManufactureYear: 2024,
                PrimaryFuelType: "Petrol",
                SecondaryFuelType: null,
                BaseCurrency: "CZK",
                InitialOdometerKm: 10_000));

        VehicleDetailResponse vehicle = (await vehicleResp.Content.ReadFromJsonAsync<VehicleDetailResponse>())!;

        HttpResponseMessage maintResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/maintenance",
            new CreateMaintenanceRequest(
                PerformedOn: new DateOnly(2026, 10, 10),
                OdometerKm: 12_000,
                Category: "RegularService",
                Title: "Roční prohlídka",
                OriginalAmount: 4800m));

        MaintenanceDetailResponse maint = (await maintResp.Content.ReadFromJsonAsync<MaintenanceDetailResponse>())!;

        HttpResponseMessage fuelingResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/vehicles/{vehicle.Id}/fuelings",
            new SaveFuelingRequest(
                FueledAtUtc: new DateTimeOffset(2026, 10, 12, 9, 0, 0, TimeSpan.Zero),
                OdometerKm: 12_250,
                FuelType: "Petrol",
                Quantity: 38.5m,
                OriginalAmount: 1463m));

        FuelingResponse fueling = (await fuelingResp.Content.ReadFromJsonAsync<FuelingResponse>())!;

        // 1. Disguised executable named "invoice.pdf" must be rejected with 400 Bad Request
        byte[] fakePdfBytes = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00];
        using (MultipartFormDataContent badForm = BuildMultipartFile(fakePdfBytes, "invoice.pdf", "application/pdf"))
        {
            using HttpResponseMessage badResp = await ownerClient.PostAsync(
                new Uri($"/api/v1/vehicles/{vehicle.Id}/maintenance/{maint.Id}/attachments", UriKind.Relative),
                badForm);
            badResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        // 2. Upload valid PDF invoice to maintenance record
        byte[] validPdfBytes = "%PDF-1.7\n%GarageLogiq Invoice Test Payload\n%%EOF"u8.ToArray();
        AttachmentResponse uploadedPdf;
        using (MultipartFormDataContent pdfForm = BuildMultipartFile(validPdfBytes, "Faktura_Jarov.pdf", "application/pdf"))
        {
            using HttpResponseMessage uploadResp = await ownerClient.PostAsync(
                new Uri($"/api/v1/vehicles/{vehicle.Id}/maintenance/{maint.Id}/attachments", UriKind.Relative),
                pdfForm);
            uploadResp.StatusCode.ShouldBe(HttpStatusCode.Created);
            uploadedPdf = (await uploadResp.Content.ReadFromJsonAsync<AttachmentResponse>())!;
        }

        uploadedPdf.OriginalFileName.ShouldBe("Faktura_Jarov.pdf");
        uploadedPdf.ContentType.ShouldBe("application/pdf");
        uploadedPdf.SizeBytes.ShouldBe(validPdfBytes.Length);

        // 3. Upload valid PNG receipt photo to fueling record
        byte[] validPngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03, 0x04, 0x05];
        AttachmentResponse uploadedPng;
        using (MultipartFormDataContent pngForm = BuildMultipartFile(validPngBytes, "uctenka_orlen.png", "image/png"))
        {
            using HttpResponseMessage uploadPngResp = await ownerClient.PostAsync(
                new Uri($"/api/v1/vehicles/{vehicle.Id}/fuelings/{fueling.Id}/attachments", UriKind.Relative),
                pngForm);
            uploadPngResp.StatusCode.ShouldBe(HttpStatusCode.Created);
            uploadedPng = (await uploadPngResp.Content.ReadFromJsonAsync<AttachmentResponse>())!;
        }

        // Verify both physical files exist on local disk inside isolated test storage root
        Directory.GetFiles(factory.StorageRootPath, "*", SearchOption.AllDirectories).Length.ShouldBe(2);

        // 4. Stranger must receive 404 Not Found on download (anti-IDOR), while owner downloads exact bytes with nosniff!
        (await strangerClient.GetAsync(
                new Uri($"/api/v1/vehicles/{vehicle.Id}/attachments/{uploadedPdf.Id}", UriKind.Relative)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using (HttpResponseMessage downloadResp = await ownerClient.GetAsync(
                   new Uri($"/api/v1/vehicles/{vehicle.Id}/attachments/{uploadedPdf.Id}", UriKind.Relative)))
        {
            downloadResp.StatusCode.ShouldBe(HttpStatusCode.OK);
            downloadResp.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
            downloadResp.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");

            byte[] downloadedBytes = await downloadResp.Content.ReadAsByteArrayAsync();
            downloadedBytes.ShouldBe(validPdfBytes);
        }

        // 5. Deleting the parent MaintenanceRecord dispatches MaintenanceRecordDeletedDomainEvent
        //    and removes the physical PDF file from disk while leaving the Fueling PNG intact!
        using HttpResponseMessage delMaint = await ownerClient.DeleteAsync(
            new Uri($"/api/v1/vehicles/{vehicle.Id}/maintenance/{maint.Id}", UriKind.Relative));
        delMaint.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        string[] remainingAfterMaintDelete = Directory.GetFiles(factory.StorageRootPath, "*", SearchOption.AllDirectories);
        remainingAfterMaintDelete.Length.ShouldBe(1);
        remainingAfterMaintDelete[0].ShouldEndWith(".png");

        // 6. Deleting the Vehicle dispatches VehicleDeletedDomainEvent and removes ALL remaining vehicle files from disk!
        using HttpResponseMessage delVehicle = await ownerClient.DeleteAsync(
            new Uri($"/api/v1/vehicles/{vehicle.Id}", UriKind.Relative));
        delVehicle.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Directory.GetFiles(factory.StorageRootPath, "*", SearchOption.AllDirectories).ShouldBeEmpty();
        uploadedPng.Id.ShouldNotBe(Guid.Empty);
    }

    private static MultipartFormDataContent BuildMultipartFile(byte[] bytes, string fileName, string contentType)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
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
