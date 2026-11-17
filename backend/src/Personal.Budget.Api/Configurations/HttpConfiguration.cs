using Microsoft.AspNetCore.HttpOverrides;

namespace Personal.Budget.Api.Configurations;

internal static class HttpConfiguration
{
    public static void UseHttpConfiguration(this IApplicationBuilder app)
    {
        var forwardedHeaders = new ForwardedHeadersOptions
        {
            ForwardedHeaders =
                ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedHost,
        };

        // Trust the reverse proxy in front of the API (e.g. Docker network).
        // Only safe as long as the API is not directly reachable from outside.
        forwardedHeaders.KnownIPNetworks.Clear();
        forwardedHeaders.KnownProxies.Clear();

        app.UseForwardedHeaders(forwardedHeaders)
            .UseExceptionHandler()
            .UseStatusCodePages()
            .UseCors();
    }
}
