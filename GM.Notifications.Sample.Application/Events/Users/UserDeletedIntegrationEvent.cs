using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

/// <summary>Identity deleted a user (UserId in the envelope): Notifications erases everything it holds about them.</summary>
[MessageIdentity("user.deleted")]
public sealed record UserDeletedIntegrationEvent : IntegrationEvent;
