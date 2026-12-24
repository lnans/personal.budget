using System.Net;
using Api.Authentication;
using Api.Features.Auth;
using Microsoft.EntityFrameworkCore;

namespace Api.Tests.Auth;

public sealed class ChangePasswordTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private const string Endpoint = "/auth/password";
    private const string NewPassword = "New!Password1";
    private static readonly DateTimeOffset ChangeTime = TestTimeProvider.StartTime.AddHours(1);

    private Task<HttpResponseMessage> ChangeAsync(string currentPassword, string newPassword)
    {
        Time.UtcNow = ChangeTime;
        return Client.PutAsJsonAsync(
            Endpoint,
            new ChangePasswordRequest(currentPassword, newPassword),
            Ct
        );
    }

    [Fact]
    public async Task Change_WithValidRequest_ReturnsNoContent()
    {
        var response = await ChangeAsync(CurrentUserPassword, NewPassword);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Change_WithValidRequest_SavesNewPassword()
    {
        var response = await ChangeAsync(CurrentUserPassword, NewPassword);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
        var saved = await Db.Users.AsNoTracking().SingleAsync(u => u.Id == CurrentUser.Id, Ct);
        Assert.True(PasswordHasher.Verify(NewPassword, saved.PasswordHash));
        Assert.False(PasswordHasher.Verify(CurrentUserPassword, saved.PasswordHash));
        Assert.DoesNotContain(NewPassword, saved.PasswordHash);
        Assert.Equal(ChangeTime, saved.UpdatedAt);
    }

    [Fact]
    public async Task Change_WithValidRequest_AllowsSignInWithNewPasswordOnly()
    {
        var response = await ChangeAsync(CurrentUserPassword, NewPassword);
        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);

        await SignInAsync(CurrentUserLogin, NewPassword);
        var oldPassword = await AnonymousClient.PostAsJsonAsync(
            "/auth/sign-in",
            new SignInRequest(CurrentUserLogin, CurrentUserPassword),
            Ct
        );
        await oldPassword.ShouldBeValidationProblemAsync(
            new() { [""] = ["user.credentials.invalid"] }
        );
    }

    [Fact]
    public async Task Change_WithValidRequest_RevokesOtherSessionsOnly()
    {
        var other = await SignInAsync(CurrentUserLogin, CurrentUserPassword);

        var response = await ChangeAsync(CurrentUserPassword, NewPassword);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
        var revoked = await Db
            .Sessions.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.AccessTokenHash == SessionTokens.Hash(other.AccessToken), Ct);
        Assert.Equal(ChangeTime, revoked.DeletedAt);
        var me = await Client.GetAsync("/auth/me", Ct);
        await me.ShouldHaveStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Change_WithWrongCurrentPassword_ReturnsCurrentPasswordIncorrect()
    {
        var response = await ChangeAsync("Wrong!Password1", NewPassword);

        await response.ShouldBeValidationProblemAsync(
            new() { ["currentPassword"] = ["user.current_password.incorrect"] }
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("Short!1")]
    public async Task Change_WithTooShortPassword_ReturnsPasswordTooShort(string newPassword)
    {
        var response = await ChangeAsync(CurrentUserPassword, newPassword);

        await response.ShouldBeValidationProblemAsync(
            new() { ["newPassword"] = ["user.password.too_short"] }
        );
    }

    [Theory]
    [InlineData('a')]
    [InlineData(' ')]
    public async Task Change_WithTooLongPassword_ReturnsPasswordTooLong(char character)
    {
        var response = await ChangeAsync(CurrentUserPassword, new string(character, 129));

        await response.ShouldBeValidationProblemAsync(
            new() { ["newPassword"] = ["user.password.too_long"] }
        );
    }

    [Fact]
    public async Task Change_WithInvalidRequest_SavesNothing()
    {
        var other = await SignInAsync(CurrentUserLogin, CurrentUserPassword);

        var response = await ChangeAsync("Wrong!Password1", NewPassword);

        await response.ShouldHaveStatusAsync(HttpStatusCode.BadRequest);
        var saved = await Db.Users.AsNoTracking().SingleAsync(u => u.Id == CurrentUser.Id, Ct);
        Assert.True(PasswordHasher.Verify(CurrentUserPassword, saved.PasswordHash));
        Assert.Equal(TestTimeProvider.StartTime, saved.UpdatedAt);
        Assert.True(
            await Db.Sessions.AnyAsync(
                s => s.AccessTokenHash == SessionTokens.Hash(other.AccessToken),
                Ct
            )
        );
    }

    [Fact]
    public async Task Change_WithoutToken_ReturnsUnauthorized()
    {
        var response = await AnonymousClient.PutAsJsonAsync(
            Endpoint,
            new ChangePasswordRequest(CurrentUserPassword, NewPassword),
            Ct
        );

        await response.ShouldBeUnauthorizedAsync();
    }

    [Fact]
    public async Task Change_WithInvalidNewPassword_SavesNothing()
    {
        var other = await SignInAsync(CurrentUserLogin, CurrentUserPassword);

        var response = await ChangeAsync(CurrentUserPassword, "short");

        await response.ShouldHaveStatusAsync(HttpStatusCode.BadRequest);
        var saved = await Db.Users.AsNoTracking().SingleAsync(u => u.Id == CurrentUser.Id, Ct);
        Assert.True(PasswordHasher.Verify(CurrentUserPassword, saved.PasswordHash));
        Assert.Equal(TestTimeProvider.StartTime, saved.UpdatedAt);
        Assert.True(
            await Db.Sessions.AnyAsync(
                s => s.AccessTokenHash == SessionTokens.Hash(other.AccessToken),
                Ct
            )
        );
    }

    [Fact]
    public async Task Change_WithValidRequest_KeepsSessionsOfOtherUsers()
    {
        await SeedUserAsync("jane", "Jane!Password1");
        var janeTokens = await SignInAsync("jane", "Jane!Password1");

        var response = await ChangeAsync(CurrentUserPassword, NewPassword);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
        using var jane = ClientWithToken(janeTokens.AccessToken);
        var me = await jane.GetAsync("/auth/me", Ct);
        await me.ShouldHaveStatusAsync(HttpStatusCode.OK);
    }
}
