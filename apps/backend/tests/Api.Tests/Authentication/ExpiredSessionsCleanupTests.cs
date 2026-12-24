using System.Net;
using Api.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests.Authentication;

public sealed class ExpiredSessionsCleanupTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private ExpiredSessionsCleanup Cleanup => Services.GetRequiredService<ExpiredSessionsCleanup>();

    [Fact]
    public async Task Delete_WithExpiredRefreshToken_DeletesSession()
    {
        Time.UtcNow = TestTimeProvider.StartTime + ApiFactory.RefreshTokenLifetime;

        var deleted = await Cleanup.DeleteExpiredSessionsAsync(Ct);

        Assert.Equal(1, deleted);
        Assert.False(await Db.Sessions.IgnoreQueryFilters().AnyAsync(Ct));
    }

    [Fact]
    public async Task Delete_WithValidRefreshToken_KeepsSession()
    {
        Time.UtcNow = TestTimeProvider.StartTime + ApiFactory.AccessTokenLifetime;

        var deleted = await Cleanup.DeleteExpiredSessionsAsync(Ct);

        Assert.Equal(0, deleted);
        Assert.True(await Db.Sessions.AnyAsync(Ct));
    }

    [Fact]
    public async Task Delete_WithExpiredAndValidSessions_DeletesOnlyExpiredOne()
    {
        Time.UtcNow = TestTimeProvider.StartTime.AddDays(1);
        var tokens = await SignInAsync(CurrentUserLogin, CurrentUserPassword);
        Time.UtcNow = TestTimeProvider.StartTime + ApiFactory.RefreshTokenLifetime;

        var deleted = await Cleanup.DeleteExpiredSessionsAsync(Ct);

        Assert.Equal(1, deleted);
        var session = await Db.Sessions.IgnoreQueryFilters().AsNoTracking().SingleAsync(Ct);
        Assert.Equal(SessionTokens.Hash(tokens.AccessToken), session.AccessTokenHash);
    }

    [Fact]
    public async Task Delete_WithRevokedSession_DeletesSession()
    {
        var response = await Client.PostAsync("/auth/sign-out", null, Ct);
        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);

        var deleted = await Cleanup.DeleteExpiredSessionsAsync(Ct);

        Assert.Equal(1, deleted);
        Assert.False(await Db.Sessions.IgnoreQueryFilters().AnyAsync(Ct));
    }

    [Fact]
    public async Task Delete_WithExpiredSession_KeepsUser()
    {
        Time.UtcNow = TestTimeProvider.StartTime + ApiFactory.RefreshTokenLifetime;

        await Cleanup.DeleteExpiredSessionsAsync(Ct);

        Assert.True(await Db.Users.AnyAsync(u => u.Id == CurrentUser.Id, Ct));
    }
}
