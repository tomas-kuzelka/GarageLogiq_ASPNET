using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Users;
using GarageLogiq.Infrastructure.Authentication;
using GarageLogiq.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Users;

public sealed class UserDomainAndCryptoTests
{
    [Theory]
    [InlineData("  Tomas.Novak@Example.COM  ", "tomas.novak@example.com")]
    [InlineData("driver+garage@domain.cz", "driver+garage@domain.cz")]
    public void Email_Create_WithValidInput_ShouldNormalizeToLowercase(string raw, string expected)
    {
        Result<Email> result = Email.Create(raw);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("missing-at-symbol.cz")]
    [InlineData("@nodomain.cz")]
    [InlineData("user@nodot")]
    [InlineData("user@.leadingdot.cz")]
    [InlineData("two@@signs.cz")]
    public void Email_Create_WithInvalidInput_ShouldReturnValidationFailure(string raw)
    {
        Result<Email> result = Email.Create(raw);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.InvalidEmail);
    }

    [Fact]
    public void User_Register_ShouldCreateActiveUserAndRaiseDomainEvent()
    {
        Email email = Email.Create("owner@garagelogiq.cz").Value;
        DateTimeOffset now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

        Result<User> result = User.Register(email, "hashed-pw", "  Tomáš Novák  ", now);

        result.IsSuccess.ShouldBeTrue();
        User user = result.Value;
        user.FullName.ShouldBe("Tomáš Novák");
        user.IsActive.ShouldBeTrue();
        user.EmailConfirmed.ShouldBeFalse();
        user.Role.ShouldBe(UserRole.User);
        user.DomainEvents.Single().ShouldBeOfType<UserRegisteredDomainEvent>();
    }

    [Fact]
    public void User_SetActiveStatus_WhenAdminTargetsSelf_ShouldFailWithCannotDeactivateSelf()
    {
        Email email = Email.Create("admin@garagelogiq.cz").Value;
        User admin = User.Register(email, "hashed-pw", "Admin", DateTimeOffset.UtcNow, UserRole.Admin, true).Value;

        Result result = admin.SetActiveStatus(isActive: false, actingAdminUserId: admin.Id);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.CannotDeactivateSelf);
        admin.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void PasswordHasher_ShouldVerifyMatchingPassword_AndRejectTamperedOrWrongPassword()
    {
        var hasher = new PasswordHasher();

        string hash1 = hasher.Hash("StrongPass123!");
        string hash2 = hasher.Hash("StrongPass123!");

        hash1.ShouldNotBe(hash2); // Unique random salt per hash
        hasher.Verify("StrongPass123!", hash1).ShouldBeTrue();
        hasher.Verify("WrongPass123!", hash1).ShouldBeFalse();
        hasher.Verify("StrongPass123!", "corrupted$hash").ShouldBeFalse();
    }

    [Fact]
    public void TokenProvider_ShouldCreateSignedJwtAndDeterministicTokenHashes()
    {
        IOptions<AuthOptions> options = Options.Create(new AuthOptions
        {
            JwtSigningKey = "unit-test-signing-key-with-at-least-32-bytes-length!!",
            Issuer = "GarageLogiq.Tests",
            Audience = "GarageLogiq.Client",
            AccessTokenMinutes = 15
        });

        var tokenProvider = new TokenProvider(options, TimeProvider.System);
        User user = User.Register(
            Email.Create("driver@garagelogiq.cz").Value,
            "hash",
            "Driver",
            DateTimeOffset.UtcNow,
            UserRole.Admin,
            emailConfirmed: true).Value;

        AccessTokenResult jwt = tokenProvider.CreateAccessToken(user);
        GeneratedSecurityToken secureToken = tokenProvider.GenerateSecureToken();

        jwt.Token.Split('.').Length.ShouldBe(3);
        secureToken.RawToken.ShouldNotBeNullOrWhiteSpace();
        tokenProvider.ComputeTokenHash(secureToken.RawToken).ShouldBe(secureToken.TokenHash);
    }
}
