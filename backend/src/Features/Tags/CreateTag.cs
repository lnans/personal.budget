using Microsoft.AspNetCore.Http.HttpResults;
using Personal.Budget.App.Common;
using Personal.Budget.App.Persistence;
using Personal.Budget.App.Persistence.Entities;

namespace Personal.Budget.App.Features.Tags;

public sealed class CreateTag
{
    public sealed record TagRequest(string? Name, string? Color);

    public sealed record TagResponse(
        Guid Id,
        string Name,
        string Color,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt
    );

    public void MapEndpoint(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/tags", Create).WithName(nameof(CreateTag)).WithTags("Tags");

    private static async Task<Results<Created<TagResponse>, ValidationProblem>> Create(
        TagRequest req,
        AppDbContext db,
        TimeProvider time,
        CancellationToken ct
    ) =>
        await Tag.Create(req.Name, req.Color, time.GetUtcNow())
            .ThenApply(tag => db.Tags.Add(tag))
            .ThenApplyAsync(_ => db.SaveChangesAsync(ct))
            .Map(tag => new TagResponse(tag.Id, tag.Name, tag.Color, tag.CreatedAt, tag.UpdatedAt))
            .Match(tag => tag.ToCreated($"/tags/{tag.Id}"), errors => errors.ToValidationProblem());
}
