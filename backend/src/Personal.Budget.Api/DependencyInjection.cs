using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Personal.Budget.Api.Common;
using Personal.Budget.Api.Persistence;

namespace Personal.Budget.Api;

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
                .ValidateOnStart();

        public void AddApiServices() =>
            services
                .AddSingleton(TimeProvider.System)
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
