using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Features.Auth;

public sealed record RefreshSessionRequest(string RefreshToken);

public sealed record RefreshSessionResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt
);

internal sealed class RefreshSession() : ApiEndpoint(HttpMethod.Post, "/auth/refresh", Handle)
{
    public override void Configure(RouteHandlerBuilder builder) =>
        builder.AllowAnonymous().ProducesProblem(StatusCodes.Status401Unauthorized);

    private static async Task<
        Results<Ok<RefreshSessionResponse>, Results<ValidationProblem, ProblemHttpResult>>
    > Handle(
        RefreshSessionRequest req,
        AppDbContext db,
        TimeProvider time,
        IOptions<AppSettings> settings,
        CancellationToken ct
    )
    {
        var hash = SessionTokens.Hash(req.RefreshToken ?? string.Empty);
        var session = await db.Sessions.FirstOrDefaultAsync(
            s => s.RefreshTokenHash == hash && db.Users.Any(u => u.Id == s.UserId),
            ct
        );
        if (session is null)
        {
            return Session.Errors.RefreshTokenInvalid.ToResult();
        }

        var now = time.GetUtcNow();
        var tokens = SessionTokens.Issue(settings.Value.Auth, now);
        var refreshResult = session.Refresh(
            tokens.AccessTokenHash,
            tokens.AccessTokenExpiresAt,
            tokens.RefreshTokenHash,
            tokens.RefreshTokenExpiresAt,
            now
        );
        if (refreshResult.IsFailure(out var sessionErrors, out _))
        {
            return sessionErrors.ToResult();
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request refreshed with the same token first: only one of them may succeed.
            return Session.Errors.RefreshTokenInvalid.ToResult();
        }

        return TypedResults.Ok(
            new RefreshSessionResponse(
                tokens.AccessToken,
                tokens.AccessTokenExpiresAt,
                tokens.RefreshToken,
                tokens.RefreshTokenExpiresAt
            )
        );
    }
}
