using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

/// <summary>A user's language (ka, ru or en) changed. Not published by Identity yet (see docs/events.md).</summary>
[MessageIdentity("user.language-changed")]
public sealed record UserLanguageChangedIntegrationEvent(string Language) : IntegrationEvent;
