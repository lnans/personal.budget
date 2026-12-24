using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Api.Common;

namespace Api.Authentication;

internal sealed record SessionTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt
)
{
    private const int TokenSize = 32;

    public string AccessTokenHash => Hash(AccessToken);
    public string RefreshTokenHash => Hash(RefreshToken);

    public static SessionTokens Issue(AuthSettings settings, DateTimeOffset now) =>
        new(
            Generate(),
            now + settings.AccessTokenLifetime,
            Generate(),
            now + settings.RefreshTokenLifetime
        );

    // Tokens are random and long enough that a fast, unsalted hash is safe: the database never
    // holds a usable token, and a token can still be looked up by its hash.
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Generate() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenSize));
}
