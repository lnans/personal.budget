namespace Api.Common;

internal sealed class AppSettings
{
    public string Database { get; init; } = null!;
    public AuthSettings Auth { get; init; } = new();
    public DefaultUserSettings DefaultUser { get; init; } = new();
}

internal sealed class AuthSettings
{
    public TimeSpan AccessTokenLifetime { get; init; }
    public TimeSpan RefreshTokenLifetime { get; init; }
    public TimeSpan SessionCleanupInterval { get; init; }
}

// Only read when the database has no user yet: it can be removed from the configuration afterwards.
internal sealed class DefaultUserSettings
{
    public string? Login { get; init; }
    public string? Password { get; init; }
}
