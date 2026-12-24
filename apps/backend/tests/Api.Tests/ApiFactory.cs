using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Api.Tests;

internal sealed class ApiFactory(string databaseConnectionString, TimeProvider timeProvider)
    : WebApplicationFactory<IAssemblyMarker>
{
    // Longer than any time shift of the tests, so that only the expiry tests see expired tokens.
    public static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromDays(7);
    public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);

    // Tests call the cleanup themselves: its timer must never fire during a test run.
    private static readonly TimeSpan SessionCleanupInterval = TimeSpan.FromDays(1);
    public const string DefaultUserLogin = "admin";
    public const string DefaultUserPassword = "Default!Password1";

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseSetting("Database", databaseConnectionString)
            .UseSetting("Auth:AccessTokenLifetime", AccessTokenLifetime.ToString())
            .UseSetting("Auth:RefreshTokenLifetime", RefreshTokenLifetime.ToString())
            .UseSetting("Auth:SessionCleanupInterval", SessionCleanupInterval.ToString())
            .UseSetting("DefaultUser:Login", DefaultUserLogin)
            .UseSetting("DefaultUser:Password", DefaultUserPassword)
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureServices(services =>
                services.RemoveAll<TimeProvider>().AddSingleton(timeProvider)
            );
}
