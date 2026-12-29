using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Orders;

/// <summary>
/// Something happened to an order that one of its two people should hear about. RecipientUserId is that person; the
/// envelope's UserId is who did it. RecipientRole is "customer" or "specialist". Status is one of "new", "accepted",
/// "declined", "onTheWay", "started", "finished", "cancelled", "approved", "autoApproved", "reported",
/// "changeProposed", "changeWithdrawn", "changeAccepted", "changeDeclined", "changeExpired", "cancelledAfterChange",
/// "reminder" (the appointment is a few hours away), and what staff did: "rescheduled" (another time), "reassigned" (another
/// specialist) and "detailsChanged" (the address or comment).
/// </summary>
[MessageIdentity("order.status-changed")]
public sealed record OrderStatusChangedIntegrationEvent(
    Guid OrderId,
    long OrderNumber,
    Guid RecipientUserId,
    string RecipientRole,
    string Status,
    string? ServiceName) : IntegrationEvent
{
    /// <summary>When the work begins (UTC); set for a "reminder", "rescheduled" and "reassigned".</summary>
    public DateTime? AppointmentAt { get; init; }

    /// <summary>Who does the work now; set for "reassigned".</summary>
    public string? SpecialistName { get; init; }
}
