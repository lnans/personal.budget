using System.Security.Claims;
using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Tags;

public sealed record EditTagRequest(
    [property: ValidatedBy<Tag>(nameof(Tag.ValidName))] string Name,
    [property: ValidatedBy<Tag>(nameof(Tag.ValidColor))] string Color
);

public sealed record EditTagResponse(
    Guid Id,
    string Name,
    string Color,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

internal sealed class EditTag() : ApiEndpoint(HttpMethod.Put, "/tags/{id:guid}", Edit)
{
    private static async Task<
        Results<Ok<EditTagResponse>, Results<ValidationProblem, ProblemHttpResult>>
    > Edit(
        Guid id,
        EditTagRequest req,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken ct
    )
    {
        // Another user's tag is reported as not found, so its existence never leaks.
        var userId = user.UserId;
        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct);
        if (tag is null)
        {
            return Tag.Errors.NotFound.ToResult();
        }

        if (tag.Edit(req.Name, req.Color, time.GetUtcNow()).IsFailure(out var tagErrors, out _))
        {
            return tagErrors.ToResult();
        }

        await db.SaveChangesAsync(ct);

        var result = new EditTagResponse(tag.Id, tag.Name, tag.Color, tag.CreatedAt, tag.UpdatedAt);
        return TypedResults.Ok(result);
    }
}
