using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Api.Tests;

internal sealed class ApiFactory(string databaseConnectionString, TimeProvider timeProvider)
    : WebApplicationFactory<IAssemblyMarker>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseSetting("Database", databaseConnectionString)
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureServices(services =>
                services.RemoveAll<TimeProvider>().AddSingleton(timeProvider)
            );
}
