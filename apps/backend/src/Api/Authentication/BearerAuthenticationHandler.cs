using System.Security.Claims;
using System.Text.Encodings.Web;
using Api.Common;
using Api.Persistence;
using Api.Persistence.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Api.Authentication;

internal sealed class BearerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext db,
    TimeProvider time
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Bearer";
    private const string Prefix = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? header = Request.Headers.Authorization;
        if (header is null || !header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var hash = SessionTokens.Hash(header[Prefix.Length..].Trim());
        var now = time.GetUtcNow();
        var session = await db
            .Sessions.AsNoTracking()
            .Where(s =>
                s.AccessTokenHash == hash
                && s.AccessTokenExpiresAt > now
                && db.Users.Any(u => u.Id == s.UserId)
            )
            .Select(s => new { s.Id, s.UserId })
            .FirstOrDefaultAsync(Context.RequestAborted);

        if (session is null)
        {
            return AuthenticateResult.Fail("Invalid or expired access token.");
        }

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, session.UserId.ToString()),
            new(CurrentUser.SessionIdClaim, session.Id.ToString()),
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers[HeaderNames.WWWAuthenticate] = SchemeName;
        return Session.Errors.Unauthorized.ToResult().ExecuteAsync(Context);
    }
}
