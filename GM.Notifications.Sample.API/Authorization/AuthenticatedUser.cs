using System.Security.Claims;

namespace GM.Notifications.Sample.API.Authorization;

public static class AuthenticatedUser
{
    /// <summary>
    /// The user id from the validated token's subject, or null when there is none. Deliberately not
    /// <c>ICurrentActor.UserId</c>: that prefers the <c>X-GM-User-Id</c> gateway header, which any caller can send.
    /// </summary>
    public static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (principal.Identity?.IsAuthenticated != true) return null;
        return Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }
}
