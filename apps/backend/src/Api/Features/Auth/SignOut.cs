using System.Security.Claims;
using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Auth;

internal sealed class SignOut() : ApiEndpoint(HttpMethod.Post, "/auth/sign-out", Handle)
{
    private static async Task<
        Results<NoContent, Results<ValidationProblem, ProblemHttpResult>>
    > Handle(ClaimsPrincipal user, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var sessionId = user.SessionId;
        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return Session.Errors.Unauthorized.ToResult();
        }

        if (session.Revoke(time.GetUtcNow()).IsFailure(out var sessionErrors, out _))
        {
            return sessionErrors.ToResult();
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
