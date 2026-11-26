using System.Globalization;
using System.Security.Cryptography;
using GarageLogiq.Application.Abstractions.Authentication;

namespace GarageLogiq.Infrastructure.Authentication;

/// <summary>
/// Implements OWASP-recommended PBKDF2-HMAC-SHA512 password hashing with per-password random salts
/// and constant-time comparison.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private const string CurrentFormatVersion = "v1";
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 64;
    private const int Iterations = 210_000;

    /// <inheritdoc />
    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA512,
            HashSizeBytes);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{CurrentFormatVersion}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}");
    }

    /// <inheritdoc />
    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(passwordHash))
        {
            return false;
        }

        string[] parts = passwordHash.Split('$');
        if (parts.Length != 4 ||
            !string.Equals(parts[0], CurrentFormatVersion, StringComparison.Ordinal) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int iterations) ||
            iterations <= 0)
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expectedHash = Convert.FromBase64String(parts[3]);

            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA512,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
