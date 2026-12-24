using System.Security.Claims;
using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Auth;

public sealed record ChangePasswordRequest(
    string CurrentPassword,
    [property: ValidatedBy<User>(nameof(User.ValidPassword))] string NewPassword
);

internal sealed class ChangePassword() : ApiEndpoint(HttpMethod.Put, "/auth/password", Change)
{
    // Every other session is signed out, so a leaked password or token stops working.
    private static async Task<
        Results<NoContent, Results<ValidationProblem, ProblemHttpResult>>
    > Change(
        ChangePasswordRequest req,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        CancellationToken ct
    )
    {
        var userId = user.UserId;
        var sessionId = user.SessionId;
        var now = time.GetUtcNow();
        var currentUser = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (currentUser is null)
        {
            return Session.Errors.Unauthorized.ToResult();
        }

        if (!PasswordHasher.Verify(req.CurrentPassword, currentUser.PasswordHash))
        {
            return User.Errors.CurrentPasswordIncorrect.ToResult();
        }

        var changeResult = currentUser.ChangePassword(req.NewPassword, PasswordHasher.Hash, now);
        if (changeResult.IsFailure(out var userErrors, out _))
        {
            return userErrors.ToResult();
        }

        var otherSessions = await db
            .Sessions.Where(s => s.UserId == userId && s.Id != sessionId)
            .ToListAsync(ct);
        foreach (var session in otherSessions)
        {
            if (session.Revoke(now).IsFailure(out var sessionErrors, out _))
            {
                return sessionErrors.ToResult();
            }
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
