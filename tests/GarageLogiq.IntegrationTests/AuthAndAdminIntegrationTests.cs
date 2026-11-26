using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GarageLogiq.Api.Endpoints;
using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Application.Features.Auth.Common;
using GarageLogiq.Application.Features.Auth.ConfirmEmail;
using GarageLogiq.Application.Features.Auth.Login;
using GarageLogiq.Application.Features.Auth.PasswordRecovery;
using GarageLogiq.Application.Features.Auth.Refresh;
using GarageLogiq.Application.Features.Auth.Register;
using GarageLogiq.Application.Features.Users;
using GarageLogiq.Domain.Users;
using GarageLogiq.Infrastructure.Persistence;
using GarageLogiq.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace GarageLogiq.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class AuthAndAdminIntegrationTests(IntegrationTestWebAppFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RegisterConfirmLoginProfileAndRefreshReuseDetection_ShouldWorkEndToEnd()
    {
        using HttpClient client = factory.CreateClient();

        // 1. Register user
        var registerCmd = new RegisterUserCommand("Jan.Svoboda@Example.cz", "GaragePass123", "Jan Svoboda");
        using HttpResponseMessage regResponse = await client.PostAsJsonAsync("/api/v1/auth/register", registerCmd);
        regResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        RegisterUserResponse? regBody = await regResponse.Content.ReadFromJsonAsync<RegisterUserResponse>();
        regBody.ShouldNotBeNull();
        regBody.Email.ShouldBe("jan.svoboda@example.cz");
        regBody.EmailConfirmationRequired.ShouldBeTrue();

        // 2. Login before email confirmation must return 403 Forbidden
        var loginCmd = new LoginUserCommand("jan.svoboda@example.cz", "GaragePass123");
        using HttpResponseMessage prematureLogin = await client.PostAsJsonAsync("/api/v1/auth/login", loginCmd);
        prematureLogin.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 3. Confirm email using captured token
        string? confirmationToken = factory.EmailSender.GetLatestConfirmationToken("jan.svoboda@example.cz");
        confirmationToken.ShouldNotBeNullOrWhiteSpace();

        using HttpResponseMessage confirmResp = await client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new ConfirmEmailCommand(confirmationToken));
        confirmResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // 4. Login succeeds and returns tokens
        using HttpResponseMessage loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", loginCmd);
        loginResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthTokensResponse? tokens1 = await loginResp.Content.ReadFromJsonAsync<AuthTokensResponse>();
        tokens1.ShouldNotBeNull();

        // 5. Fetch & update profile using Bearer token
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens1.AccessToken);

        UserProfileResponse? profile = await client.GetFromJsonAsync<UserProfileResponse>("/api/v1/users/me");
        profile.ShouldNotBeNull();
        profile.FullName.ShouldBe("Jan Svoboda");

        using HttpResponseMessage updateResp = await client.PutAsJsonAsync(
            "/api/v1/users/me",
            new UpdateUserProfileCommand("Ing. Jan Svoboda"));
        updateResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        // 6. Rotate refresh token (tokens1 -> tokens2)
        using HttpResponseMessage refreshResp = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshSessionCommand(tokens1.RefreshToken));
        refreshResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        AuthTokensResponse? tokens2 = await refreshResp.Content.ReadFromJsonAsync<AuthTokensResponse>();
        tokens2.ShouldNotBeNull();
        tokens2.RefreshToken.ShouldNotBe(tokens1.RefreshToken);

        // 7. Replay already rotated tokens1 -> triggers reuse detection and invalidates tokens2 as well!
        using HttpResponseMessage replayResp = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshSessionCommand(tokens1.RefreshToken));
        replayResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using HttpResponseMessage compromisedChainResp = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshSessionCommand(tokens2.RefreshToken));
        compromisedChainResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ForgotAndResetPassword_ShouldAllowLoginWithNewPassword_AndRejectOldPassword()
    {
        using HttpClient client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserCommand("petr@garagelogiq.cz", "InitialPass123", "Petr Dvořák"));

        using HttpResponseMessage forgotResp = await client.PostAsJsonAsync(
            "/api/v1/auth/forgot-password",
            new ForgotPasswordCommand("petr@garagelogiq.cz"));
        forgotResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        string? resetToken = factory.EmailSender.GetLatestPasswordResetToken("petr@garagelogiq.cz");
        resetToken.ShouldNotBeNullOrWhiteSpace();

        using HttpResponseMessage resetResp = await client.PostAsJsonAsync(
            "/api/v1/auth/reset-password",
            new ResetPasswordCommand(resetToken, "NewSecurePass456"));
        resetResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using HttpResponseMessage oldLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginUserCommand("petr@garagelogiq.cz", "InitialPass123"));
        oldLogin.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using HttpResponseMessage newLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginUserCommand("petr@garagelogiq.cz", "NewSecurePass456"));
        newLogin.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminEndpoints_ShouldEnforceRolePolicy_SupportSearch_AndDeactivateTargetUser()
    {
        // Seed one Admin user and one standard User directly in DB
        Guid adminId;
        Guid memberId;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            IPasswordHasher hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

            User admin = User.Register(
                Email.Create("admin@garagelogiq.cz").Value,
                hasher.Hash("AdminPass123"),
                "Hlavní Administrátor",
                DateTimeOffset.UtcNow,
                UserRole.Admin,
                emailConfirmed: true).Value;

            User member = User.Register(
                Email.Create("karel. mechanik@garagelogiq.cz".Replace(" ", string.Empty, StringComparison.Ordinal)).Value,
                hasher.Hash("MemberPass123"),
                "Karel Mechanik",
                DateTimeOffset.UtcNow,
                UserRole.User,
                emailConfirmed: true).Value;

            adminId = admin.Id;
            memberId = member.Id;

            db.Users.AddRange(admin, member);
            await db.SaveChangesAsync();
        }

        using HttpClient client = factory.CreateClient();

        // Standard user must receive 403 Forbidden on /api/v1/admin/users
        HttpResponseMessage memberLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginUserCommand("karel.mechanik@garagelogiq.cz", "MemberPass123"));
        AuthTokensResponse memberTokens = (await memberLogin.Content.ReadFromJsonAsync<AuthTokensResponse>())!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", memberTokens.AccessToken);
        using HttpResponseMessage forbiddenResp = await client.GetAsync(new Uri("/api/v1/admin/users", UriKind.Relative));
        forbiddenResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Admin user can search users and deactivate Karel, but cannot deactivate self
        HttpResponseMessage adminLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginUserCommand("admin@garagelogiq.cz", "AdminPass123"));
        AuthTokensResponse adminTokens = (await adminLogin.Content.ReadFromJsonAsync<AuthTokensResponse>())!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminTokens.AccessToken);

        PagedList<UserSummaryResponse>? filtered = await client.GetFromJsonAsync<PagedList<UserSummaryResponse>>(
            "/api/v1/admin/users?search=mechanik");
        filtered.ShouldNotBeNull();
        filtered.TotalCount.ShouldBe(1);
        filtered.Items.Single().Id.ShouldBe(memberId);

        using HttpResponseMessage selfDeactivate = await client.PatchAsJsonAsync(
            $"/api/v1/admin/users/{adminId}/status",
            new UpdateUserStatusRequest(IsActive: false));
        selfDeactivate.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using HttpResponseMessage deactivateMember = await client.PatchAsJsonAsync(
            $"/api/v1/admin/users/{memberId}/status",
            new UpdateUserStatusRequest(IsActive: false));
        deactivateMember.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Deactivated user's refresh token was revoked and login is blocked with 403
        using HttpResponseMessage blockedRefresh = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshSessionCommand(memberTokens.RefreshToken));
        blockedRefresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
