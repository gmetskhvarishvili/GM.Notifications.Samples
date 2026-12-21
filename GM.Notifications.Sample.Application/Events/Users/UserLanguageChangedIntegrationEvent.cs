using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Users;

/// <summary>A user's language (ka, ru or en) changed. Published by Identity's PATCH /me/preferences, only on a real change.</summary>
[MessageIdentity("user.language.changed")]
public sealed record UserLanguageChangedIntegrationEvent(string Language) : IntegrationEvent;
