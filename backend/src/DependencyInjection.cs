using Microsoft.EntityFrameworkCore;
using Personal.Budget.Api.Persistence;

namespace Personal.Budget.Api;

internal static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public void AddApiServices() =>
            services
                .AddProblemDetails()
                .AddCors(o =>
                    o.AddDefaultPolicy(p =>
                        p.AllowAnyHeader()
                            .AllowAnyOrigin()
                            .AllowAnyMethod()
                            .WithExposedHeaders("Content-Disposition")
                    )
                );

        public void AddPersistenceServices(string connectionString) =>
            services
                .AddDbContext<AppDbContext>(config => config.UseSqlServer(connectionString))
                .AddScoped<AppDbContextInitializer>()
                .AddSingleton(TimeProvider.System);
    }
}
