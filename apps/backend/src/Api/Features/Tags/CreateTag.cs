using System.Security.Claims;
using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Features.Tags;

public sealed record CreateTagRequest(
    [property: ValidatedBy<Tag>(nameof(Tag.ValidName))] string Name,
    [property: ValidatedBy<Tag>(nameof(Tag.ValidColor))] string Color
);

public sealed record CreateTagResponse(
    Guid Id,
    string Name,
    string Color,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

internal sealed class CreateTag() : ApiEndpoint(HttpMethod.Post, "/tags", Create)
{
    private static async Task<
        Results<Created<CreateTagResponse>, Results<ValidationProblem, ProblemHttpResult>>
    > Create(
        CreateTagRequest req,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken ct
    )
    {
        var now = time.GetUtcNow();
        var tagResult = Tag.Create(user.UserId, req.Name, req.Color, now);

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
