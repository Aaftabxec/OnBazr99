using System.Security.Cryptography;
using OnBazr.Application.Abstractions;

namespace OnBazr.Infrastructure.Services;

/// <summary>PBKDF2 with a random salt per password. Stored as "v1.iterations.salt.hash" so the cost can be raised later.</summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private const int Iterations = 210_000;
    private const int SaltBytes = 16, HashBytes = 32;
    // Used when there is no stored hash, so a missing account takes as long to check as a real one.
    private static readonly string Dummy = new PasswordHasher().Hash("dummy-password-for-timing");

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string? hash)
    {
        var real = hash is not null;
        var parts = (hash ?? Dummy).Split('.');
        if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iterations) || iterations < 1)
            return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected) && real;
        }
        catch (FormatException) { return false; }
    }
}
