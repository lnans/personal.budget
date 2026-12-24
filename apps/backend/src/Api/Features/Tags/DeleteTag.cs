using System.Security.Claims;
using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Tags;

internal sealed class DeleteTag() : ApiEndpoint(HttpMethod.Delete, "/tags/{id:guid}", Delete)
{
    private static async Task<
        Results<NoContent, Results<ValidationProblem, ProblemHttpResult>>
    > Delete(
        Guid id,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken ct
    )
    {
        var userId = user.UserId;
        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct);
        if (tag is null)
        {
            return Tag.Errors.NotFound.ToResult();
        }

        if (tag.Delete(time.GetUtcNow()).IsFailure(out var tagErrors, out _))
        {
            return tagErrors.ToResult();
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
