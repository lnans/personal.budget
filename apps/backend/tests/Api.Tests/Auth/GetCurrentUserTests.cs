using System.Net;
using Api.Features.Auth;

namespace Api.Tests.Auth;

public sealed class GetCurrentUserTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private const string Endpoint = "/auth/me";

    [Fact]
    public async Task Get_WithToken_ReturnsCurrentUser()
    {
        var response = await Client.GetAsync(Endpoint, Ct);

        var user = await response.ShouldHaveBodyAsync<GetCurrentUserResponse>(HttpStatusCode.OK);
        Assert.Equal(CurrentUser.Id, user.Id);
        Assert.Equal(CurrentUserLogin, user.Login);
        Assert.Equal(TestTimeProvider.StartTime, user.CreatedAt);
        Assert.Equal(TestTimeProvider.StartTime, user.UpdatedAt);
    }

    [Fact]
    public async Task Get_WithoutToken_ReturnsUnauthorized()
    {
        var response = await AnonymousClient.GetAsync(Endpoint, Ct);

        await response.ShouldBeUnauthorizedAsync();
    }

    [Theory]
    [InlineData("Bearer unknown-token")]
    [InlineData("Basic dGVzdGVyOnRlc3Rlcg==")]
    public async Task Get_WithInvalidAuthorizationHeader_ReturnsUnauthorized(string header)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint);
        request.Headers.TryAddWithoutValidation("Authorization", header);

        var response = await AnonymousClient.SendAsync(request, Ct);

        await response.ShouldBeUnauthorizedAsync();
    }

    [Fact]
    public async Task Get_WithExpiredToken_ReturnsUnauthorized()
    {
        Time.UtcNow = TestTimeProvider.StartTime + ApiFactory.AccessTokenLifetime;

        var response = await Client.GetAsync(Endpoint, Ct);

        await response.ShouldBeUnauthorizedAsync();
    }

    [Fact]
    public async Task Get_WithDeletedUser_ReturnsUnauthorized()
    {
        await SoftDeleteUserAsync(CurrentUser);

        var response = await Client.GetAsync(Endpoint, Ct);

        await response.ShouldBeUnauthorizedAsync();
    }
}
