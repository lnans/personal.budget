using Microsoft.AspNetCore.Http.HttpResults;
using Personal.Budget.Api.Common;
using Personal.Budget.Api.Configurations;
using Personal.Budget.Api.Generators;
using Personal.Budget.Api.Persistence;
using Personal.Budget.Api.Persistence.Entities;

namespace Personal.Budget.Api.Features.Tags;

public sealed class CreateTag : IEndpoint
{
    public sealed record CreateTagRequest(string Name, string Color);

    public sealed record CreateTagResponse(
        Guid Id,
        string Name,
        string Color,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt
    ) : TypeScriptGenerated;

    public void MapEndpoint(IEndpointRouteBuilder endpoints) => endpoints.MapPost("/tags", Create);

    private static async Task<
        Results<Ok<CreateTagResponse>, Results<ValidationProblem, ProblemHttpResult>>
    > Create(CreateTagRequest req, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var tagResult = Tag.Create(req.Name, req.Color, now);

        return await tagResult.MatchAsync(
            async tag =>
            {
                db.Tags.Add(tag);
                await db.SaveChangesAsync(ct);

                return TypedResults.Ok(
                    new CreateTagResponse(tag.Id, tag.Name, tag.Color, tag.CreatedAt, tag.UpdatedAt)
                );
            },
            errors => errors.ToResult()
        );
    }
}
