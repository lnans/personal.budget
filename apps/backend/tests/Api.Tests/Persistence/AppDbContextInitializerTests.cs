using Api.Authentication;
using Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Api.Tests.Persistence;

public sealed class AppDbContextInitializerTests(ApiTestFixture fixture)
    : ApiTestBase(fixture, authenticated: false)
{
    [Fact]
    public async Task Initialise_WithoutUser_CreatesDefaultUser()
    {
        await Services.InitialiseDatabaseAsync();

        var user = await Db.Users.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(ApiFactory.DefaultUserLogin, user.Login);
        Assert.True(PasswordHasher.Verify(ApiFactory.DefaultUserPassword, user.PasswordHash));
        Assert.Equal(Time.UtcNow, user.CreatedAt);
    }

    [Fact]
    public async Task Initialise_WithoutUser_AllowsDefaultUserToSignIn()
    {
        await Services.InitialiseDatabaseAsync();

        var tokens = await SignInAsync(ApiFactory.DefaultUserLogin, ApiFactory.DefaultUserPassword);

        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
    }

    [Fact]
    public async Task Initialise_WithExistingUser_CreatesNoUser()
    {
        var existing = await SeedUserAsync("jane", "Jane!Password1");

        await Services.InitialiseDatabaseAsync();

        var user = await Db.Users.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(existing.Id, user.Id);
    }

    [Fact]
    public async Task Initialise_WithOnlyDeletedUser_CreatesNoUser()
    {
        var existing = await SeedUserAsync("jane", "Jane!Password1");
        await SoftDeleteUserAsync(existing);

        await Services.InitialiseDatabaseAsync();

        Assert.False(await Db.Users.AnyAsync(Ct));
    }

    [Fact]
    public async Task Initialise_Twice_CreatesOneUser()
    {
        await Services.InitialiseDatabaseAsync();
        await Services.InitialiseDatabaseAsync();

        Assert.Equal(1, await Db.Users.CountAsync(Ct));
    }

    [Theory]
    [InlineData("DefaultUser:Login")]
    [InlineData("DefaultUser:Password")]
    public async Task Start_WithoutUserAndDefaultUserSetting_Fails(string setting)
    {
        await using var api = Fixture.WithSettings(
            new Dictionary<string, string?> { [setting] = "" }
        );

        var error = Assert.Throws<InvalidOperationException>(() => api.Services);

        Assert.Contains("'DefaultUser:Login' and 'DefaultUser:Password'", error.Message);
        Assert.False(await Db.Users.AnyAsync(Ct));
    }

    [Fact]
    public async Task Start_WithInvalidDefaultUser_Fails()
    {
        await using var api = Fixture.WithSettings(
            new Dictionary<string, string?> { ["DefaultUser:Password"] = "short" }
        );

        var error = Assert.Throws<InvalidOperationException>(() => api.Services);

        Assert.Contains("The default user is invalid", error.Message);
        Assert.False(await Db.Users.AnyAsync(Ct));
    }
}
