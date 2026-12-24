using System.Net;
using Api.Authentication;
using Microsoft.EntityFrameworkCore;

namespace Api.Tests.Auth;

public sealed class SignOutTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private const string Endpoint = "/auth/sign-out";
    private static readonly DateTimeOffset SignOutTime = TestTimeProvider.StartTime.AddHours(1);

    [Fact]
    public async Task SignOut_WithToken_ReturnsNoContent()
    {
        var response = await Client.PostAsync(Endpoint, null, Ct);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task SignOut_WithToken_RevokesOnlyCurrentSession()
    {
        var tokens = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        var otherTokens = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        Time.UtcNow = SignOutTime;
        using var client = ClientWithToken(tokens.AccessToken);

        var response = await client.PostAsync(Endpoint, null, Ct);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
        var revoked = await Db
            .Sessions.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.AccessTokenHash == SessionTokens.Hash(tokens.AccessToken), Ct);
        Assert.Equal(SignOutTime, revoked.DeletedAt);
        Assert.Equal(SignOutTime, revoked.UpdatedAt);
        var other = await Db
            .Sessions.AsNoTracking()
            .SingleAsync(s => s.AccessTokenHash == SessionTokens.Hash(otherTokens.AccessToken), Ct);
        Assert.Null(other.DeletedAt);
    }

    [Fact]
    public async Task SignOut_WithToken_RejectsTokenAfterwards()
    {
        var response = await Client.PostAsync(Endpoint, null, Ct);
        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);

        var me = await Client.GetAsync("/auth/me", Ct);

        await me.ShouldBeUnauthorizedAsync();
    }

    [Fact]
    public async Task SignOut_WithoutToken_ReturnsUnauthorized()
    {
        var response = await AnonymousClient.PostAsync(Endpoint, null, Ct);

        await response.ShouldBeUnauthorizedAsync();
    }
}
