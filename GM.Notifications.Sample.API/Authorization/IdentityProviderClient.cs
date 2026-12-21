using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;

namespace GM.Notifications.Sample.API.Authorization;

/// <summary>
/// Validates access tokens with the Identity provider (RFC 7662 introspection over HTTP), the same way
/// GM.Identity.Sample.Service.API does. Identity is the source of truth; this service keeps no session state.
/// </summary>
public interface IIdentityProviderClient
{
    Task<IntrospectionResult> IntrospectAsync(string token, CancellationToken cancellationToken);
}

internal sealed class IdentityProviderClient(
    HttpClient httpClient, IConfiguration configuration, IMemoryCache cache) : IIdentityProviderClient
{
    // Set IdentityApi:ClientId and IdentityApi:ClientSecret outside source control (user secrets or the
    // IdentityApi__ClientSecret environment variable). Without them every token is treated as inactive.
    private readonly string? _clientId = configuration["IdentityApi:ClientId"];
    private readonly string? _clientSecret = configuration["IdentityApi:ClientSecret"];

    // Short-lived cache so a hot token isn't introspected on every request. Bounds how long a revoked token
    // can still pass, so keep it small (default 30s). Capped by the token's own expiry.
    private readonly TimeSpan _cacheTtl =
        TimeSpan.FromSeconds(Math.Max(0, configuration.GetValue("IdentityApi:IntrospectionCacheSeconds", 30)));

    public async Task<IntrospectionResult> IntrospectAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_clientId) || string.IsNullOrEmpty(_clientSecret))
            return IntrospectionResult.Inactive; // not configured: fail closed

        var key = "introspect:" + Hash(token);
        if (_cacheTtl > TimeSpan.Zero && cache.TryGetValue<IntrospectionResult>(key, out var cached))
            return cached!;

        IntrospectionResult result;
        try
        {
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["token"] = token,
                ["token_type_hint"] = "access_token",
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret,
            });

            using var response = await httpClient.PostAsync(new Uri("connect/introspect", UriKind.Relative), content, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return IntrospectionResult.Inactive; // transient failure: do not cache

            result = await response.Content.ReadFromJsonAsync<IntrospectionResult>(cancellationToken)
                     ?? IntrospectionResult.Inactive;
        }
        catch (HttpRequestException)
        {
            return IntrospectionResult.Inactive; // provider unreachable: do not cache
        }

        // Cache the provider's answer (active or inactive), never longer than the token's own lifetime.
        var ttl = _cacheTtl;
        if (result.Active && result.Exp is { } exp)
        {
            var remaining = DateTimeOffset.FromUnixTimeSeconds(exp) - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero) return result; // already expired: don't cache
            if (remaining < ttl) ttl = remaining;
        }

        if (ttl > TimeSpan.Zero)
            cache.Set(key, result, ttl);

        return result;
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>The provider's RFC 7662 introspection response (the fields this service uses).</summary>
public sealed record IntrospectionResult(
    [property: JsonPropertyName("active")] bool Active,
    [property: JsonPropertyName("sub")] string? Sub,
    [property: JsonPropertyName("client_id")] string? ClientId,
    [property: JsonPropertyName("scope")] string? Scope,
    [property: JsonPropertyName("exp")] long? Exp)
{
    public static readonly IntrospectionResult Inactive = new(false, null, null, null, null);
}
