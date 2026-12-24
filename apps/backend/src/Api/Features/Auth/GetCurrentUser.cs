using System.Security.Claims;
using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Auth;

public sealed record GetCurrentUserResponse(
    Guid Id,
    string Login,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

internal sealed class GetCurrentUser() : ApiEndpoint(HttpMethod.Get, "/auth/me", Get)
{
    private static async Task<
        Results<Ok<GetCurrentUserResponse>, Results<ValidationProblem, ProblemHttpResult>>
    > Get(ClaimsPrincipal user, AppDbContext db, CancellationToken ct)
    {
        var userId = user.UserId;
        var result = await db
            .Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new GetCurrentUserResponse(u.Id, u.Login, u.CreatedAt, u.UpdatedAt))
            .FirstOrDefaultAsync(ct);

        if (result is null)
        {
            return Session.Errors.Unauthorized.ToResult();
        }

        return TypedResults.Ok(result);
    }
}
