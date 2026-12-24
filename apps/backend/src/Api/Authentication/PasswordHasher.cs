using System.Globalization;
using System.Security.Cryptography;

namespace Api.Authentication;

// PBKDF2-HMAC-SHA256. The hash stores its algorithm and iteration count, so that both can be
// raised later without invalidating the passwords already saved.
internal static class PasswordHasher
{
    private const string Algorithm = "pbkdf2-sha256";
    private const int Iterations = 600_000; // OWASP recommendation for PBKDF2-HMAC-SHA256.
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const char Separator = '.';

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Derive(password, salt, Iterations);

        return string.Join(
            Separator,
            Algorithm,
            Iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(key)
        );
    }

    private static readonly Lazy<string> UnknownUserHash = new(() =>
        Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(SaltSize)))
    );

    // Spends the same time as a real check, so that response times do not reveal which logins exist.
    public static void VerifyUnknownUser(string? password) =>
        Verify(password, UnknownUserHash.Value);

    public static bool Verify(string? password, string hash)
    {
        if (
            string.IsNullOrEmpty(password)
            || !TryParse(hash, out var iterations, out var salt, out var key)
        )
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Derive(password, salt, iterations), key);
    }

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize);

    private static bool TryParse(string hash, out int iterations, out byte[] salt, out byte[] key)
    {
        iterations = 0;
        salt = key = [];

        var parts = hash.Split(Separator);
        if (
            parts is not [Algorithm, var iterationsPart, var saltPart, var keyPart]
            || !int.TryParse(iterationsPart, CultureInfo.InvariantCulture, out iterations)
            || iterations <= 0
        )
        {
            return false;
        }

        try
        {
            salt = Convert.FromBase64String(saltPart);
            key = Convert.FromBase64String(keyPart);
            return key.Length == KeySize;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
