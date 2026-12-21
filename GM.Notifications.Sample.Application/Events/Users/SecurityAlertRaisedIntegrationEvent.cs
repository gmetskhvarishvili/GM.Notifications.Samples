using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

/// <summary>
/// A security-relevant account event (blocked, locked out, password changed). Subject is the email or phone the
/// alert is for; AlertType is one of Identity's SecurityAlertTypes (AccountBlocked, AccountLockedOut, PasswordChanged).
/// </summary>
[MessageIdentity("user.security.alert")]
public sealed record SecurityAlertRaisedIntegrationEvent(
    [property: SensitiveData] string Subject,
    string AlertType) : IntegrationEvent;
