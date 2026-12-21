using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

// MessageIdentity must match the alias on the publisher (GM.Identity) so Wolverine resolves this
// local type from the incoming cross-service message-type header.
[MessageIdentity("user.registered")]
public sealed record UserRegisteredIntegrationEvent(
    [property: SensitiveData] string? Email,
    [property: SensitiveData] string? Username,
    [property: SensitiveData] string? PhoneNumber) : IntegrationEvent
{
    /// <summary>The consents the user accepted at registration (type and document version), as Identity sends them.</summary>
    public IReadOnlyCollection<RegisteredConsent> Consents { get; init; } = [];
}

/// <summary>A consent accepted at registration; Notifications' copy of Identity's contract.</summary>
public sealed record RegisteredConsent(string ConsentType, string DocumentVersion);
