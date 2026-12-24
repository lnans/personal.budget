using Microsoft.AspNetCore.HttpOverrides;

namespace Api.Configurations;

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

        app.UseForwardedHeaders(forwardedHeaders)
            .UseExceptionHandler()
            .UseStatusCodePages()
            .UseCors()
            .UseAuthentication()
            .UseAuthorization();
    }
}
