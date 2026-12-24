using Api.Authentication;
using Api.Common;
using Api.Configurations.OpenApi;
using Api.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api;

internal static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public void AddAppSettings(IConfiguration configuration) =>
            services
                .AddOptions<AppSettings>()
                .Bind(configuration)
                .Validate(
                    s => !string.IsNullOrWhiteSpace(s.Database),
                    "The 'Database' connection string is missing."
                )
                .Validate(
                    s => s.Auth.AccessTokenLifetime > TimeSpan.Zero,
                    "'Auth:AccessTokenLifetime' must be a positive duration."
                )
                .Validate(
                    s => s.Auth.RefreshTokenLifetime > s.Auth.AccessTokenLifetime,
                    "'Auth:RefreshTokenLifetime' must be longer than 'Auth:AccessTokenLifetime'."
                )
                .Validate(
                    s => s.Auth.SessionCleanupInterval > TimeSpan.Zero,
                    "'Auth:SessionCleanupInterval' must be a positive duration."
                )
                .ValidateOnStart();

        public void AddAuthServices()
        {
            services
                .AddAuthentication(BearerAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, BearerAuthenticationHandler>(
                    BearerAuthenticationHandler.SchemeName,
                    configureOptions: null
                );

            services
                .AddAuthorizationBuilder()
                .SetFallbackPolicy(
                    new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()
                );

            services
                .AddSingleton<ExpiredSessionsCleanup>()
                .AddHostedService(provider =>
                    provider.GetRequiredService<ExpiredSessionsCleanup>()
                );
        }

        public void AddApiServices() =>
            services
                .AddSingleton(TimeProvider.System)
                .AddOpenApi(o =>
                    o.AddSchemaTransformer<ValidationRulesSchemaTransformer>()
                        .AddSchemaTransformer<ValidationProblemSchemaTransformer>()
                        .AddDocumentTransformer<BearerSecurityTransformer>()
                        .AddOperationTransformer<BearerSecurityTransformer>()
                )
                .AddProblemDetails()
                .AddCors(o =>
                    o.AddDefaultPolicy(p =>
                        p.AllowAnyHeader()
                            .AllowAnyOrigin()
                            .AllowAnyMethod()
                            .WithExposedHeaders("Content-Disposition")
                    )
                );

        public void AddPersistenceServices() =>
            services
                .AddDbContext<AppDbContext>(
                    (provider, config) =>
                        config.UseSqlServer(
                            provider.GetRequiredService<IOptions<AppSettings>>().Value.Database
                        )
                )
                .AddScoped<AppDbContextInitializer>();
    }
}
