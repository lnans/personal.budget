using System.Net;
using Api.Features.Tags;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Tests.Tags;

public sealed class EditTagTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private static readonly DateTimeOffset EditTime = TestTimeProvider.StartTime.AddDays(1);

    private static string Endpoint(Guid id) => $"/tags/{id}";

    private Task<Tag> SeedTagAsync() => SeedTagAsync(CurrentUser.Id);

    private async Task<Tag> SeedTagAsync(Guid userId)
    {
        Assert.False(
            Tag.Create(userId, "Groceries", "#FF5733", Time.UtcNow).IsFailure(out _, out var tag)
        );
        Db.Tags.Add(tag);
        await Db.SaveChangesAsync(Ct);
        Time.UtcNow = EditTime;
        return tag;
    }

    [Fact]
    public async Task Edit_WithValidRequest_ReturnsEditedTag()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest("Rent", "#00AA00"),
            Ct
        );

        var tag = await response.ShouldHaveBodyAsync<EditTagResponse>(HttpStatusCode.OK);
        Assert.Equal(seeded.Id, tag.Id);
        Assert.Equal("Rent", tag.Name);
        Assert.Equal("#00AA00", tag.Color);
        Assert.Equal(TestTimeProvider.StartTime, tag.CreatedAt);
        Assert.Equal(EditTime, tag.UpdatedAt);
    }

    [Fact]
    public async Task Edit_WithUnnormalizedValues_ReturnsNormalizedTag()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest("  Rent  ", " #00aa00 "),
            Ct
        );

        var tag = await response.ShouldHaveBodyAsync<EditTagResponse>(HttpStatusCode.OK);
        Assert.Equal("Rent", tag.Name);
        Assert.Equal("#00AA00", tag.Color);
    }

    [Fact]
    public async Task Edit_WithValidRequest_SavesTag()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest(" Rent ", "#00aa00"),
            Ct
        );

        await response.ShouldHaveStatusAsync(HttpStatusCode.OK);
        var saved = await Db.Tags.AsNoTracking().SingleAsync(t => t.Id == seeded.Id, Ct);
        Assert.Equal("Rent", saved.Name);
        Assert.Equal("#00AA00", saved.Color);
        Assert.Equal(TestTimeProvider.StartTime, saved.CreatedAt);
        Assert.Equal(EditTime, saved.UpdatedAt);
        Assert.Null(saved.DeletedAt);
    }

    [Fact]
    public async Task Edit_WithUnknownId_ReturnsTagNotFound()
    {
        var response = await Client.PutAsJsonAsync(
            Endpoint(Guid.NewGuid()),
            new EditTagRequest("Rent", "#00AA00"),
            Ct
        );

        var problem = await response.ShouldHaveBodyAsync<ProblemDetails>(HttpStatusCode.NotFound);
        Assert.Equal("tag.not_found", problem.Extensions["code"]?.ToString());
    }

    [Fact]
    public async Task Edit_WithOtherUserTag_ReturnsTagNotFound()
    {
        var otherUser = await SeedUserAsync("jane", "Jane!Password1");
        var seeded = await SeedTagAsync(otherUser.Id);

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest("Rent", "#00AA00"),
            Ct
        );

        var problem = await response.ShouldHaveBodyAsync<ProblemDetails>(HttpStatusCode.NotFound);
        Assert.Equal("tag.not_found", problem.Extensions["code"]?.ToString());
        var saved = await Db.Tags.AsNoTracking().SingleAsync(t => t.Id == seeded.Id, Ct);
        Assert.Equal("Groceries", saved.Name);
        Assert.Equal(otherUser.Id, saved.UserId);
        Assert.Equal(TestTimeProvider.StartTime, saved.UpdatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Edit_WithoutName_ReturnsNameRequired(string name)
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest(name, "#00AA00"),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["name"] = ["tag.name.required"] });
    }

    [Fact]
    public async Task Edit_WithTooLongName_ReturnsNameTooLong()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest(new string('a', 16), "#00AA00"),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["name"] = ["tag.name.too_long"] });
    }

    [Fact]
    public async Task Edit_WithoutColor_ReturnsColorRequired()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest("Rent", ""),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["color"] = ["tag.color.required"] });
    }

    [Theory]
    [InlineData("00AA00")]
    [InlineData("#00AA0")]
    [InlineData("#GGAA00")]
    public async Task Edit_WithInvalidColor_ReturnsColorInvalid(string color)
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest("Rent", color),
            Ct
        );

        await response.ShouldBeValidationProblemAsync(new() { ["color"] = ["tag.color.invalid"] });
    }

    [Fact]
    public async Task Edit_WithInvalidRequest_SavesNothing()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest("", "#00AA00"),
            Ct
        );

        await response.ShouldHaveStatusAsync(HttpStatusCode.BadRequest);
        var saved = await Db.Tags.AsNoTracking().SingleAsync(t => t.Id == seeded.Id, Ct);
        Assert.Equal("Groceries", saved.Name);
        Assert.Equal("#FF5733", saved.Color);
        Assert.Equal(TestTimeProvider.StartTime, saved.UpdatedAt);
    }

    [Fact]
    public async Task Edit_WithoutToken_ReturnsUnauthorized()
    {
        var seeded = await SeedTagAsync();

        var response = await AnonymousClient.PutAsJsonAsync(
            Endpoint(seeded.Id),
            new EditTagRequest("Rent", "#00AA00"),
            Ct
        );

        await response.ShouldBeUnauthorizedAsync();
        var saved = await Db.Tags.AsNoTracking().SingleAsync(t => t.Id == seeded.Id, Ct);
        Assert.Equal("Groceries", saved.Name);
    }
}
