using System.Net;
using Api.Features.Tags;

namespace Api.Tests.Tags;

public sealed class CreateTagTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private const string Endpoint = "/tags";

    [Fact]
    public async Task Create_WithValidRequest_ReturnsCreatedTag()
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest("Groceries", "#FF5733"),
            Ct
        );

        var tag = await response.ShouldHaveBodyAsync<CreateTagResponse>(HttpStatusCode.Created);
        Assert.NotEqual(Guid.Empty, tag.Id);
        Assert.Equal("Groceries", tag.Name);
        Assert.Equal("#FF5733", tag.Color);
        Assert.Equal(Time.UtcNow, tag.CreatedAt);
        Assert.Equal(Time.UtcNow, tag.UpdatedAt);
        Assert.Equal($"/tags/{tag.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Create_WithUnnormalizedValues_ReturnsNormalizedTag()
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest("  Groceries  ", " #ff5733 "),
            Ct
        );

        var tag = await response.ShouldHaveBodyAsync<CreateTagResponse>(HttpStatusCode.Created);
        Assert.Equal("Groceries", tag.Name);
        Assert.Equal("#FF5733", tag.Color);
    }

    [Fact]
    public async Task Create_WithValidRequest_SavesTag()
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest(" Groceries ", "#ff5733"),
            Ct
        );

        var created = await response.ShouldHaveBodyAsync<CreateTagResponse>(HttpStatusCode.Created);
        var saved = await Db.Tags.FindAsync([created.Id], Ct);
        Assert.NotNull(saved);
        Assert.Equal("Groceries", saved.Name);
        Assert.Equal("#FF5733", saved.Color);
        Assert.Equal(CurrentUser.Id, saved.UserId);
        Assert.Equal(Time.UtcNow, saved.CreatedAt);
        Assert.Equal(Time.UtcNow, saved.UpdatedAt);
        Assert.Null(saved.DeletedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_WithoutName_ReturnsNameRequired(string name)
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest(name, "#FF5733"),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["name"] = ["tag.name.required"] });
    }

    [Fact]
    public async Task Create_WithTooLongName_ReturnsNameTooLong()
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest(new string('a', 16), "#FF5733"),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["name"] = ["tag.name.too_long"] });
    }

    [Fact]
    public async Task Create_WithoutColor_ReturnsColorRequired()
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest("Groceries", ""),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["color"] = ["tag.color.required"] });
    }

    [Theory]
    [InlineData("FF5733")]
    [InlineData("#FF573")]
    [InlineData("#GG5733")]
    public async Task Create_WithInvalidColor_ReturnsColorInvalid(string color)
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest("Groceries", color),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["color"] = ["tag.color.invalid"] });
    }

    [Fact]
    public async Task Create_WithInvalidNameAndColor_ReturnsEveryError()
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest("", "invalid"),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(
            new() { ["name"] = ["tag.name.required"], ["color"] = ["tag.color.invalid"] }
        );
    }

    [Fact]
    public async Task Create_WithInvalidRequest_SavesNothing()
    {
        var response = await Client.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest("", "#FF5733"),
            Ct
        );

        await response.ShouldHaveStatusAsync(HttpStatusCode.BadRequest);
        Assert.Empty(Db.Tags);
    }

    [Fact]
    public async Task Create_WithoutToken_ReturnsUnauthorized()
    {
        var response = await AnonymousClient.PostAsJsonAsync(
            Endpoint,
            new CreateTagRequest("Groceries", "#FF5733"),
            Ct
        );

        await response.ShouldBeUnauthorizedAsync();
        Assert.Empty(Db.Tags);
    }
}
