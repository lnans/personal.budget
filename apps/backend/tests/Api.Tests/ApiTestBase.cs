using System.Net;
using System.Net.Http.Headers;
using Api.Authentication;
using Api.Features.Auth;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

[Collection(ApiTestCollection.Name)]
public abstract class ApiTestBase(ApiTestFixture fixture, bool authenticated = true)
    : IAsyncLifetime
{
    protected const string CurrentUserLogin = "tester";
    protected const string CurrentUserPassword = "Tester!Password1";

    private IServiceScope? _scope;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;
    protected HttpClient Client { get; } = fixture.CreateClient();
    protected HttpClient AnonymousClient { get; } = fixture.CreateClient();
    private protected TestTimeProvider Time => fixture.Time;
    private protected IServiceProvider Services => fixture.Services;
    private protected ApiTestFixture Fixture => fixture;

    private protected User CurrentUser
    {
        get => field ?? throw new InvalidOperationException("This test is not authenticated.");
        private set;
    }

    // Its own context, separate from the API's: use it to seed data and to check what the API saved.
    private protected AppDbContext Db =>
        field ??= _scope!.ServiceProvider.GetRequiredService<AppDbContext>();

    public async ValueTask InitializeAsync()
    {
        _scope = fixture.Services.CreateScope();

        if (authenticated)
        {
            CurrentUser = await SeedUserAsync(CurrentUserLogin, CurrentUserPassword);
            var tokens = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
            Client.DefaultRequestHeaders.Authorization = Bearer(tokens.AccessToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        AnonymousClient.Dispose();
        _scope?.Dispose();
        await fixture.ResetAsync();
        GC.SuppressFinalize(this);
    }

    private protected async Task<User> SeedUserAsync(string login, string password)
    {
        Assert.False(
            User.Create(login, password, PasswordHasher.Hash, Time.UtcNow)
                .IsFailure(out _, out var user)
        );
        Db.Users.Add(user);
        await Db.SaveChangesAsync(Ct);
        return user;
    }

    // Users have no delete method yet: set DeletedAt directly.
    private protected async Task SoftDeleteUserAsync(User user)
    {
        Db.Entry(user).Property(u => u.DeletedAt).CurrentValue = Time.UtcNow;
        await Db.SaveChangesAsync(Ct);
    }

    private protected async Task<SignInResponse> SignInAsync(string login, string password)
    {
        var response = await AnonymousClient.PostAsJsonAsync(
            "/auth/sign-in",
            new SignInRequest(login, password),
            Ct
        );
        return await response.ShouldHaveBodyAsync<SignInResponse>(HttpStatusCode.OK);
    }

    private protected HttpClient ClientWithToken(string accessToken)
    {
        var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Authorization = Bearer(accessToken);
        return client;
    }

    private static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);
}
