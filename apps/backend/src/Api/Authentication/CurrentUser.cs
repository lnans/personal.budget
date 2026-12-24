using System.Security.Claims;

namespace Api.Authentication;

internal static class CurrentUser
{
    public const string SessionIdClaim = "sid";

    extension(ClaimsPrincipal principal)
    {
        public Guid UserId => ReadGuid(principal, ClaimTypes.NameIdentifier);
        public Guid SessionId => ReadGuid(principal, SessionIdClaim);
    }

    private static Guid ReadGuid(ClaimsPrincipal principal, string claim) =>
        Guid.Parse(
            principal.FindFirstValue(claim)
                ?? throw new InvalidOperationException(
                    $"The '{claim}' claim is missing: is the endpoint anonymous?"
                )
        );
}
