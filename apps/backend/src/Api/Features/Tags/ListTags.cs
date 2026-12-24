using System.Security.Claims;
using Api.Authentication;
using Api.Configurations;
using Api.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Tags;

public sealed record ListTagsItem(
    Guid Id,
    string Name,
    string Color,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

internal sealed class ListTags() : ApiEndpoint(HttpMethod.Get, "/tags", List)
{
    // Matches the tags whose name contains the search, ignoring case and surrounding spaces.
    private static async Task<Ok<IReadOnlyList<ListTagsItem>>> List(
        string? search,
        ClaimsPrincipal user,
        AppDbContext db,
        CancellationToken ct
    )
    {
        var userId = user.UserId;
        var query = db.Tags.AsNoTracking().Where(t => t.UserId == userId);

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(t => t.Name.Contains(term));
        }

        var tags = await query
            .OrderBy(t => t.Name)
            .ThenBy(t => t.CreatedAt)
            .Select(t => new ListTagsItem(t.Id, t.Name, t.Color, t.CreatedAt, t.UpdatedAt))
            .ToListAsync(ct);

        return TypedResults.Ok<IReadOnlyList<ListTagsItem>>(tags);
    }
}
