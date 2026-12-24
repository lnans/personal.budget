using Api.Authentication;
using Api.Common;
using Api.Configurations;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Features.Auth;

public sealed record SignInRequest(string Login, string Password);

public sealed record SignInResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt
);

internal sealed class SignIn() : ApiEndpoint(HttpMethod.Post, "/auth/sign-in", Handle)
{
    public override void Configure(RouteHandlerBuilder builder) => builder.AllowAnonymous();

    private static async Task<
        Results<Ok<SignInResponse>, Results<ValidationProblem, ProblemHttpResult>>
    > Handle(
        SignInRequest req,
        AppDbContext db,
        TimeProvider time,
        IOptions<AppSettings> settings,
        CancellationToken ct
    )
    {
        var login = User.NormalizeLogin(req.Login);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Login == login, ct);
        if (user is null)
        {
            PasswordHasher.VerifyUnknownUser(req.Password);
            return User.Errors.InvalidCredentials.ToResult();
        }

        if (!PasswordHasher.Verify(req.Password, user.PasswordHash))
        {
            return User.Errors.InvalidCredentials.ToResult();
        }

        var now = time.GetUtcNow();
        var tokens = SessionTokens.Issue(settings.Value.Auth, now);
        var sessionResult = Session.Create(
            user.Id,
            tokens.AccessTokenHash,
            tokens.AccessTokenExpiresAt,
            tokens.RefreshTokenHash,
            tokens.RefreshTokenExpiresAt,
            now
        );
        if (sessionResult.IsFailure(out var sessionErrors, out var session))
        {
            return sessionErrors.ToResult();
        }

        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(
            new SignInResponse(
                tokens.AccessToken,
                tokens.AccessTokenExpiresAt,
                tokens.RefreshToken,
                tokens.RefreshTokenExpiresAt
            )
        );
    }
}
