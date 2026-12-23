using Api.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

[Collection(ApiTestCollection.Name)]
public abstract class ApiTestBase(ApiTestFixture fixture) : IAsyncLifetime
{
    private IServiceScope? _scope;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;
    protected HttpClient Client => fixture.Client;
    private protected TestTimeProvider Time => fixture.Time;

    // Its own context, separate from the API's: use it to seed data and to check what the API saved.
    private protected AppDbContext Db =>
        field ??= _scope!.ServiceProvider.GetRequiredService<AppDbContext>();

    public ValueTask InitializeAsync()
    {
        _scope = fixture.Services.CreateScope();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _scope?.Dispose();
        await fixture.ResetAsync();
        GC.SuppressFinalize(this);
    }
}
