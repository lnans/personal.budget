using Microsoft.AspNetCore.Http.HttpResults;
using Personal.Budget.Api.Common;
using Personal.Budget.Api.Configurations;
using Personal.Budget.Api.Persistence;
using Personal.Budget.Api.Persistence.Entities;
using Personal.Budget.Generator;

namespace Personal.Budget.Api.Features.Tags;

public sealed record CreateTagRequest(string Name, string Color) : TypeScriptGenerated;

public sealed record CreateTagResponse(
    Guid Id,
    string Name,
    string Color,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
) : TypeScriptGenerated;

internal sealed class CreateTag() : ApiEndpoint(HttpMethod.Post, "/tags", Create)
{
    private static async Task<
        Results<Created<CreateTagResponse>, Results<ValidationProblem, ProblemHttpResult>>
    > Create(CreateTagRequest req, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var tagResult = Tag.Create(req.Name, req.Color, now);

        if (tagResult.IsFailure(out var tagErrors, out var tag))
        {
            return tagErrors.ToResult();
        }

        db.Tags.Add(tag);
        await db.SaveChangesAsync(ct);

        var result = new CreateTagResponse(
            tag.Id,
            tag.Name,
            tag.Color,
            tag.CreatedAt,
            tag.UpdatedAt
        );
        return TypedResults.Created($"/tags/{tag.Id}", result);
    }
}
