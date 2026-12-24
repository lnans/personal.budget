using System.Net;
using Api.Authentication;
using Api.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace Api.Tests.Auth;

public sealed class SignInTests(ApiTestFixture fixture) : ApiTestBase(fixture, authenticated: false)
{
    private const string Endpoint = "/auth/sign-in";
    private const string Login = "jane";
    private const string Password = "Jane!Password1";

    [Fact]
    public async Task SignIn_WithValidCredentials_ReturnsTokens()
    {
        await SeedUserAsync(Login, Password);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new SignInRequest(Login, Password),
            Ct
        );

        var tokens = await response.ShouldHaveBodyAsync<SignInResponse>(HttpStatusCode.OK);
        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
        Assert.NotEqual(tokens.AccessToken, tokens.RefreshToken);
        Assert.Equal(Time.UtcNow + ApiFactory.AccessTokenLifetime, tokens.AccessTokenExpiresAt);
        Assert.Equal(Time.UtcNow + ApiFactory.RefreshTokenLifetime, tokens.RefreshTokenExpiresAt);
    }

    [Fact]
    public async Task SignIn_WithUnnormalizedLogin_ReturnsTokens()
    {
        await SeedUserAsync(Login, Password);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new SignInRequest("  JANE ", Password),
            Ct
        );

        await response.ShouldHaveStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SignIn_WithValidCredentials_SavesSessionWithHashedTokens()
    {
        var user = await SeedUserAsync(Login, Password);

        var tokens = await SignInAsync(Login, Password);

        var session = await Db.Sessions.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(user.Id, session.UserId);
        Assert.Equal(SessionTokens.Hash(tokens.AccessToken), session.AccessTokenHash);
        Assert.Equal(SessionTokens.Hash(tokens.RefreshToken), session.RefreshTokenHash);
        Assert.Equal(tokens.AccessTokenExpiresAt, session.AccessTokenExpiresAt);
        Assert.Equal(tokens.RefreshTokenExpiresAt, session.RefreshTokenExpiresAt);
        Assert.Equal(Time.UtcNow, session.CreatedAt);
        Assert.Null(session.DeletedAt);
    }

    [Fact]
    public async Task SignIn_WithValidCredentials_ReturnsWorkingAccessToken()
    {
        await SeedUserAsync(Login, Password);
        var tokens = await SignInAsync(Login, Password);

        using var client = ClientWithToken(tokens.AccessToken);
        var response = await client.GetAsync("/auth/me", Ct);

        var user = await response.ShouldHaveBodyAsync<GetCurrentUserResponse>(HttpStatusCode.OK);
        Assert.Equal(Login, user.Login);
    }

    [Fact]
    public async Task SignIn_WithUnknownLogin_ReturnsInvalidCredentials()
    {
        await SeedUserAsync(Login, Password);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new SignInRequest("john", Password),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(
            new() { [""] = ["user.credentials.invalid"] }
        );
    }

    [Theory]
    [InlineData("Wrong!Password1")]
    [InlineData("jane!password1")]
    [InlineData("")]
    public async Task SignIn_WithWrongPassword_ReturnsInvalidCredentials(string password)
    {
        await SeedUserAsync(Login, Password);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new SignInRequest(Login, password),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(
            new() { [""] = ["user.credentials.invalid"] }
        );
    }

    [Fact]
    public async Task SignIn_WithInvalidCredentials_SavesNothing()
    {
        await SeedUserAsync(Login, Password);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new SignInRequest(Login, "Wrong!Password1"),
            Ct
        );

        await response.ShouldHaveStatusAsync(HttpStatusCode.BadRequest);
        Assert.False(await Db.Sessions.AnyAsync(Ct));
    }

    [Fact]
    public async Task SignIn_WithDeletedUser_ReturnsInvalidCredentials()
    {
        var user = await SeedUserAsync(Login, Password);
        await SoftDeleteUserAsync(user);

        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new SignInRequest(Login, Password),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(
            new() { [""] = ["user.credentials.invalid"] }
        );
    }
}
