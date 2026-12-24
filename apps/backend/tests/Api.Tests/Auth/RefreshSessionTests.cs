using System.Net;
using Api.Authentication;
using Api.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace Api.Tests.Auth;

public sealed class RefreshSessionTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private const string Endpoint = "/auth/refresh";
    private static readonly DateTimeOffset RefreshTime = TestTimeProvider.StartTime.AddDays(1);

    private async Task<SignInResponse> SignInThenWaitAsync()
    {
        var tokens = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        Time.UtcNow = RefreshTime;
        return tokens;
    }

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsNewTokens()
    {
        var previous = await SignInThenWaitAsync();

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        var tokens = await response.ShouldHaveBodyAsync<RefreshSessionResponse>(HttpStatusCode.OK);
        Assert.NotEqual(previous.AccessToken, tokens.AccessToken);
        Assert.NotEqual(previous.RefreshToken, tokens.RefreshToken);
        Assert.Equal(RefreshTime + ApiFactory.AccessTokenLifetime, tokens.AccessTokenExpiresAt);
        Assert.Equal(RefreshTime + ApiFactory.RefreshTokenLifetime, tokens.RefreshTokenExpiresAt);
    }

    [Fact]
    public async Task Refresh_WithValidToken_SavesNewTokenHashes()
    {
        var previous = await SignInThenWaitAsync();
        var sessionId = await Db
            .Sessions.Where(s => s.RefreshTokenHash == SessionTokens.Hash(previous.RefreshToken))
            .Select(s => s.Id)
            .SingleAsync(Ct);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        var tokens = await response.ShouldHaveBodyAsync<RefreshSessionResponse>(HttpStatusCode.OK);
        var session = await Db.Sessions.AsNoTracking().SingleAsync(s => s.Id == sessionId, Ct);
        Assert.Equal(SessionTokens.Hash(tokens.AccessToken), session.AccessTokenHash);
        Assert.Equal(SessionTokens.Hash(tokens.RefreshToken), session.RefreshTokenHash);
        Assert.Equal(tokens.AccessTokenExpiresAt, session.AccessTokenExpiresAt);
        Assert.Equal(tokens.RefreshTokenExpiresAt, session.RefreshTokenExpiresAt);
        Assert.Equal(TestTimeProvider.StartTime, session.CreatedAt);
        Assert.Equal(RefreshTime, session.UpdatedAt);
    }

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsWorkingAccessToken()
    {
        var previous = await SignInThenWaitAsync();
        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );
        var tokens = await response.ShouldHaveBodyAsync<RefreshSessionResponse>(HttpStatusCode.OK);

        using var client = ClientWithToken(tokens.AccessToken);
        var me = await client.GetAsync("/auth/me", Ct);

        await me.ShouldHaveStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_WithValidToken_RevokesPreviousAccessToken()
    {
        var previous = await SignInThenWaitAsync();

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        await response.ShouldHaveStatusAsync(HttpStatusCode.OK);
        using var client = ClientWithToken(previous.AccessToken);
        var me = await client.GetAsync("/auth/me", Ct);
        await me.ShouldBeUnauthorizedAsync();
    }

    [Fact]
    public async Task Refresh_WithAlreadyUsedToken_ReturnsRefreshTokenInvalid()
    {
        var previous = await SignInThenWaitAsync();
        var first = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );
        await first.ShouldHaveStatusAsync(HttpStatusCode.OK);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        await response.ShouldBeProblemAsync(
            HttpStatusCode.Unauthorized,
            "session.refresh_token.invalid"
        );
    }

    [Theory]
    [InlineData("unknown-token")]
    [InlineData("")]
    public async Task Refresh_WithUnknownToken_ReturnsRefreshTokenInvalid(string refreshToken)
    {
        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(refreshToken),
            Ct
        );

        await response.ShouldBeProblemAsync(
            HttpStatusCode.Unauthorized,
            "session.refresh_token.invalid"
        );
    }

    [Fact]
    public async Task Refresh_WithExpiredToken_ReturnsRefreshTokenInvalid()
    {
        var previous = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        Time.UtcNow = previous.RefreshTokenExpiresAt;

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        await response.ShouldBeProblemAsync(
            HttpStatusCode.Unauthorized,
            "session.refresh_token.invalid"
        );
    }

    [Fact]
    public async Task Refresh_WithExpiredToken_SavesNothing()
    {
        var previous = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        Time.UtcNow = previous.RefreshTokenExpiresAt;

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        await response.ShouldHaveStatusAsync(HttpStatusCode.Unauthorized);
        var session = await Db
            .Sessions.AsNoTracking()
            .SingleAsync(s => s.RefreshTokenHash == SessionTokens.Hash(previous.RefreshToken), Ct);
        Assert.Equal(TestTimeProvider.StartTime, session.UpdatedAt);
    }

    [Fact]
    public async Task Refresh_AfterSignOut_ReturnsRefreshTokenInvalid()
    {
        var previous = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        using var client = ClientWithToken(previous.AccessToken);
        var signOut = await client.PostAsync("/auth/sign-out", null, Ct);
        await signOut.ShouldHaveStatusAsync(HttpStatusCode.NoContent);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        await response.ShouldBeProblemAsync(
            HttpStatusCode.Unauthorized,
            "session.refresh_token.invalid"
        );
    }

    [Fact]
    public async Task Refresh_ConcurrentlyWithSameToken_SucceedsOnce()
    {
        var previous = await SignInThenWaitAsync();
        var request = new RefreshSessionRequest(previous.RefreshToken);

        var responses = await Task.WhenAll(
            Enumerable
                .Range(0, 5)
                .Select(_ => AnonymousClient.PostAsJsonAsync(Endpoint, request, Ct))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r =>
            Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode)
        );
    }

    [Fact]
    public async Task Refresh_WithDeletedUser_ReturnsRefreshTokenInvalid()
    {
        var previous = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        await SoftDeleteUserAsync(CurrentUser);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new RefreshSessionRequest(previous.RefreshToken),
            Ct
        );

        await response.ShouldBeProblemAsync(
            HttpStatusCode.Unauthorized,
            "session.refresh_token.invalid"
        );
    }
}
