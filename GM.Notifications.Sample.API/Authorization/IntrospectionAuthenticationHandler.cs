using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace GM.Notifications.Sample.API.Authorization;

/// <summary>
/// Validates the Bearer access token through the Identity provider's introspection endpoint. On an active token the
/// principal carries the provider-reported <see cref="ClaimTypes.NameIdentifier"/> (the user id), <c>client_id</c>
/// and <c>scope</c>. No Bearer header gives no result; an inactive or unknown token fails.
/// </summary>
public sealed class IntrospectionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IIdentityProviderClient provider) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Bearer";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(header) ||
            !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var token = header["Bearer ".Length..].Trim();
        if (token.Length == 0) return AuthenticateResult.NoResult();

        var result = await provider.IntrospectAsync(token, Context.RequestAborted);
        if (!result.Active) return AuthenticateResult.Fail("Inactive or unknown token.");

        var claims = new List<Claim>();
        if (Guid.TryParse(result.Sub, out _)) claims.Add(new Claim(ClaimTypes.NameIdentifier, result.Sub!));
        if (Guid.TryParse(result.ClientId, out _)) claims.Add(new Claim("client_id", result.ClientId!));
        if (!string.IsNullOrWhiteSpace(result.Scope)) claims.Add(new Claim("scope", result.Scope!));

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
