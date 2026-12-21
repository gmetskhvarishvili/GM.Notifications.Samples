using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

/// <summary>
/// A user's session on one app install was revoked, so that install must stop receiving pushes. DeviceId is the
/// client-generated install id. Not published by Identity yet, and Identity's sessions do not record a device id
/// today (see docs/events.md).
/// </summary>
[MessageIdentity("user.session-revoked")]
public sealed record SessionRevokedIntegrationEvent(string DeviceId) : IntegrationEvent;
