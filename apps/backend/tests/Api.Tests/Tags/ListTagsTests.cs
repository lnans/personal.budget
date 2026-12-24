using System.Net;
using Api.Features.Tags;
using Api.Persistence.Entities;

namespace Api.Tests.Tags;

public sealed class ListTagsTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private const string Endpoint = "/tags";

    private Task<Tag> SeedTagAsync(string name, string color = "#FF5733") =>
        SeedTagAsync(CurrentUser.Id, name, color);

    private async Task<Tag> SeedTagAsync(Guid userId, string name, string color = "#FF5733")
    {
        Assert.False(Tag.Create(userId, name, color, Time.UtcNow).IsFailure(out _, out var tag));
        Db.Tags.Add(tag);
        await Db.SaveChangesAsync(Ct);
        return tag;
    }

    [Fact]
    public async Task List_WithoutTags_ReturnsEmptyList()
    {
        var response = await Client.GetAsync(Endpoint, Ct);

        var body = await response.ShouldHaveBodyAsync<List<ListTagsItem>>(HttpStatusCode.OK);
        Assert.Empty(body);
    }

    [Fact]
    public async Task List_WithTag_ReturnsTagValues()
    {
        var seeded = await SeedTagAsync("Groceries", "#00AA00");
        Time.UtcNow = TestTimeProvider.StartTime.AddDays(1);
        Assert.False(seeded.Edit("Rent", "#00AA00", Time.UtcNow).IsFailure(out _, out _));
        await Db.SaveChangesAsync(Ct);

        var response = await Client.GetAsync(Endpoint, Ct);

        var body = await response.ShouldHaveBodyAsync<List<ListTagsItem>>(HttpStatusCode.OK);
        var tag = Assert.Single(body);
        Assert.Equal(seeded.Id, tag.Id);
        Assert.Equal("Rent", tag.Name);
        Assert.Equal("#00AA00", tag.Color);
        Assert.Equal(TestTimeProvider.StartTime, tag.CreatedAt);
        Assert.Equal(Time.UtcNow, tag.UpdatedAt);
    }

    [Fact]
    public async Task List_WithSeveralTags_ReturnsThemSortedByName()
    {
        await SeedTagAsync("Rent");
        await SeedTagAsync("Groceries");
        await SeedTagAsync("Leisure");

        var response = await Client.GetAsync(Endpoint, Ct);

        var body = await response.ShouldHaveBodyAsync<List<ListTagsItem>>(HttpStatusCode.OK);
        Assert.Equal(["Groceries", "Leisure", "Rent"], body.Select(t => t.Name));
    }

    [Fact]
    public async Task List_WithDeletedTag_ReturnsOnlyActiveTags()
    {
        var deleted = await SeedTagAsync("Rent");
        await SeedTagAsync("Groceries");
        Assert.False(deleted.Delete(Time.UtcNow).IsFailure(out _, out _));
        await Db.SaveChangesAsync(Ct);

        var response = await Client.GetAsync(Endpoint, Ct);

        var body = await response.ShouldHaveBodyAsync<List<ListTagsItem>>(HttpStatusCode.OK);
        Assert.Equal(["Groceries"], body.Select(t => t.Name));
    }

    [Fact]
    public async Task List_WithOtherUserTags_ReturnsOnlyOwnTags()
    {
        var otherUser = await SeedUserAsync("jane", "Jane!Password1");
        await SeedTagAsync(otherUser.Id, "Rent");
        var own = await SeedTagAsync("Groceries");

        var response = await Client.GetAsync(Endpoint, Ct);

        var body = await response.ShouldHaveBodyAsync<List<ListTagsItem>>(HttpStatusCode.OK);
        Assert.Equal(own.Id, Assert.Single(body).Id);
    }

    private async Task<IEnumerable<string>> ListNamesAsync(string search)
    {
        var response = await Client.GetAsync(
            $"{Endpoint}?search={Uri.EscapeDataString(search)}",
            Ct
        );
        var body = await response.ShouldHaveBodyAsync<List<ListTagsItem>>(HttpStatusCode.OK);
        return body.Select(t => t.Name);
    }

    [Fact]
    public async Task List_WithSearch_ReturnsTagsContainingIt()
    {
        await SeedTagAsync("Rent");
        await SeedTagAsync("Car rental");
        await SeedTagAsync("Groceries");

        var names = await ListNamesAsync("rent");

        Assert.Equal(["Car rental", "Rent"], names);
    }

    [Fact]
    public async Task List_WithSearchInOtherCase_ReturnsMatchingTags()
    {
        await SeedTagAsync("Groceries");

        var names = await ListNamesAsync("GROC");

        Assert.Equal(["Groceries"], names);
    }

    [Fact]
    public async Task List_WithSearchSurroundedBySpaces_IgnoresThem()
    {
        await SeedTagAsync("Groceries");

        var names = await ListNamesAsync("  ceri  ");

        Assert.Equal(["Groceries"], names);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task List_WithEmptySearch_ReturnsAllTags(string search)
    {
        await SeedTagAsync("Rent");
        await SeedTagAsync("Groceries");

        var names = await ListNamesAsync(search);

        Assert.Equal(["Groceries", "Rent"], names);
    }

    [Fact]
    public async Task List_WithSearchMatchingNothing_ReturnsEmptyList()
    {
        await SeedTagAsync("Rent");

        var names = await ListNamesAsync("travel");

        Assert.Empty(names);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("[a]")]
    public async Task List_WithWildcardSearch_MatchesItLiterally(string search)
    {
        await SeedTagAsync("Rent");
        await SeedTagAsync($"Tag {search}");

        var names = await ListNamesAsync(search);

        Assert.Equal([$"Tag {search}"], names);
    }

    [Fact]
    public async Task List_WithSearch_ReturnsOnlyOwnTags()
    {
        var otherUser = await SeedUserAsync("jane", "Jane!Password1");
        await SeedTagAsync(otherUser.Id, "Rent");
        await SeedTagAsync("Rental");

        var names = await ListNamesAsync("rent");

        Assert.Equal(["Rental"], names);
    }

    [Fact]
    public async Task List_WithoutToken_ReturnsUnauthorized()
    {
        var response = await AnonymousClient.GetAsync(Endpoint, Ct);

        await response.ShouldBeUnauthorizedAsync();
    }
}
