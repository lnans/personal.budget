using System.Net;
using Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Api.Tests.Tags;

public sealed class DeleteTagTests(ApiTestFixture fixture) : ApiTestBase(fixture)
{
    private static readonly DateTimeOffset DeleteTime = TestTimeProvider.StartTime.AddDays(1);

    private static string Endpoint(Guid id) => $"/tags/{id}";

    private Task<Tag> SeedTagAsync() => SeedTagAsync(CurrentUser.Id);

    private async Task<Tag> SeedTagAsync(Guid userId)
    {
        Assert.False(
            Tag.Create(userId, "Groceries", "#FF5733", Time.UtcNow).IsFailure(out _, out var tag)
        );
        Db.Tags.Add(tag);
        await Db.SaveChangesAsync(Ct);
        Time.UtcNow = DeleteTime;
        return tag;
    }

    private Task<Tag> FindIncludingDeletedAsync(Guid id) =>
        Db.Tags.IgnoreQueryFilters().AsNoTracking().SingleAsync(t => t.Id == id, Ct);

    [Fact]
    public async Task Delete_WithOwnTag_ReturnsNoContent()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.DeleteAsync(Endpoint(seeded.Id), Ct);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Delete_WithOwnTag_SoftDeletesTag()
    {
        var seeded = await SeedTagAsync();

        var response = await Client.DeleteAsync(Endpoint(seeded.Id), Ct);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
        var saved = await FindIncludingDeletedAsync(seeded.Id);
        Assert.Equal(DeleteTime, saved.DeletedAt);
        Assert.Equal(DeleteTime, saved.UpdatedAt);
        Assert.Equal(TestTimeProvider.StartTime, saved.CreatedAt);
        Assert.False(await Db.Tags.AnyAsync(Ct));
    }

    [Fact]
    public async Task Delete_WithOwnTag_KeepsOtherTags()
    {
        var seeded = await SeedTagAsync();
        var other = await SeedTagAsync();

        var response = await Client.DeleteAsync(Endpoint(seeded.Id), Ct);

        await response.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
        var remaining = await Db.Tags.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(other.Id, remaining.Id);
    }

    [Fact]
    public async Task Delete_WithUnknownId_ReturnsTagNotFound()
    {
        var response = await Client.DeleteAsync(Endpoint(Guid.NewGuid()), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "tag.not_found");
    }

    [Fact]
    public async Task Delete_WithDeletedTag_ReturnsTagNotFound()
    {
        var seeded = await SeedTagAsync();
        var first = await Client.DeleteAsync(Endpoint(seeded.Id), Ct);
        await first.ShouldHaveStatusAsync(HttpStatusCode.NoContent);
        Time.UtcNow = DeleteTime.AddHours(1);

        var response = await Client.DeleteAsync(Endpoint(seeded.Id), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "tag.not_found");
        var saved = await FindIncludingDeletedAsync(seeded.Id);
        Assert.Equal(DeleteTime, saved.DeletedAt);
    }

    [Fact]
    public async Task Delete_WithOtherUserTag_ReturnsTagNotFound()
    {
        var otherUser = await SeedUserAsync("jane", "Jane!Password1");
        var seeded = await SeedTagAsync(otherUser.Id);

        var response = await Client.DeleteAsync(Endpoint(seeded.Id), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "tag.not_found");
        var saved = await FindIncludingDeletedAsync(seeded.Id);
        Assert.Null(saved.DeletedAt);
    }

    [Fact]
    public async Task Delete_WithoutToken_ReturnsUnauthorized()
    {
        var seeded = await SeedTagAsync();

        var response = await AnonymousClient.DeleteAsync(Endpoint(seeded.Id), Ct);

        await response.ShouldBeUnauthorizedAsync();
        var saved = await FindIncludingDeletedAsync(seeded.Id);
        Assert.Null(saved.DeletedAt);
    }
}
