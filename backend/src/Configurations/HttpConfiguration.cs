using Microsoft.AspNetCore.HttpOverrides;

namespace Personal.Budget.Api.Configurations;

internal static class HttpConfiguration
{
    public static void UseHttpConfiguration(this IApplicationBuilder app) =>
        app.UseCors()
            .UseForwardedHeaders(
                new ForwardedHeadersOptions
                {
                    ForwardedHeaders =
                        ForwardedHeaders.XForwardedFor
                        | ForwardedHeaders.XForwardedProto
                        | ForwardedHeaders.XForwardedHost,
                }
            );
}
