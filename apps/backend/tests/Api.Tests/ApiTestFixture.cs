using Api.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MsSql;

namespace Api.Tests;

public sealed class ApiTestFixture : IAsyncLifetime
{
    private const string SqlServerImage = "mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04";

    private readonly MsSqlContainer _database = new MsSqlBuilder(SqlServerImage)
        .WithLogger(NullLogger.Instance)
        .Build();
    private ApiFactory _factory = null!;

    internal TestTimeProvider Time { get; } = new();
    internal IServiceProvider Services => _factory.Services;
    private HttpClient _startupClient = null!;

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();

        _factory = new ApiFactory(_database.GetConnectionString(), Time);

        // Creating the client starts the app, which applies the migrations and seeds the default
        // user: tests start from an empty database instead.
        _startupClient = _factory.CreateClient();
        await ResetAsync();
    }

    public HttpClient CreateClient() => _factory.CreateClient();

    // Starts another instance of the API on the same database, with these settings overridden.
    internal WebApplicationFactory<IAssemblyMarker> WithSettings(
        IReadOnlyDictionary<string, string?> settings
    ) =>
        _factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

    public async Task ResetAsync()
    {
        Time.UtcNow = TestTimeProvider.StartTime;

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(BuildDeleteAllRowsSql(db));
    }

    public async ValueTask DisposeAsync()
    {
        _startupClient.Dispose();
        await _factory.DisposeAsync();
        await _database.DisposeAsync();
    }

    // Constraints are disabled during the delete so that foreign keys never dictate the order.
    private static string BuildDeleteAllRowsSql(AppDbContext db)
    {
        var sql = db.GetService<ISqlGenerationHelper>();
        var tables = db
            .Model.GetEntityTypes()
            .Where(e => e.GetTableName() is not null)
            .Select(e => sql.DelimitIdentifier(e.GetTableName()!, e.GetSchema()))
            .Distinct()
            .ToList();

        return string.Join(
            Environment.NewLine,
            [
                .. tables.Select(t => $"ALTER TABLE {t} NOCHECK CONSTRAINT ALL;"),
                .. tables.Select(t => $"DELETE FROM {t};"),
                .. tables.Select(t => $"ALTER TABLE {t} WITH CHECK CHECK CONSTRAINT ALL;"),
            ]
        );
    }
}
