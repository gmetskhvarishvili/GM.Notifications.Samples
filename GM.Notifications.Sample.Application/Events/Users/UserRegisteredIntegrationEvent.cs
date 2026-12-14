using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

// MessageIdentity must match the alias on the publisher (GM.Identity) so Wolverine resolves this
// local type from the incoming cross-service message-type header.
[MessageIdentity("user.registered")]
public sealed record UserRegisteredIntegrationEvent(
    [property: SensitiveData] string? Email,
    [property: SensitiveData] string? Username,
    [property: SensitiveData] string? PhoneNumber) : IntegrationEvent;