using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Support;

/// <summary>
/// Support answered or closed someone's ticket while they weren't looking. RecipientUserId is that person; the envelope's
/// UserId is who did it. RecipientRole is "customer" or "specialist". Status is "answered" or "closed".
/// </summary>
[MessageIdentity("support.ticket-updated")]
public sealed record SupportTicketUpdatedIntegrationEvent(
    Guid TicketId,
    long TicketNumber,
    Guid RecipientUserId,
    string RecipientRole,
    string Status) : IntegrationEvent;
