using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

/// <summary>
/// A user's email or phone (E.164) changed, with whether each is verified. Not published by Identity yet: this is the
/// contract Notifications consumes once it is (see docs/events.md).
/// </summary>
[MessageIdentity("user.contact-changed")]
public sealed record UserContactChangedIntegrationEvent(
    [property: SensitiveData] string? Email,
    bool EmailVerified,
    [property: SensitiveData] string? Phone,
    bool PhoneVerified) : IntegrationEvent;
