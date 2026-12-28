using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Orders;

/// <summary>
/// Something happened to an order that one of its two people should hear about. RecipientUserId is that person; the
/// envelope's UserId is who did it. RecipientRole is "customer" or "specialist". Status is one of "new", "accepted",
/// "declined", "onTheWay", "started", "finished", "cancelled", "approved", "autoApproved", "reported",
/// "changeProposed", "changeWithdrawn", "changeAccepted", "changeDeclined", "changeExpired" and "cancelledAfterChange".
/// </summary>
[MessageIdentity("order.status-changed")]
public sealed record OrderStatusChangedIntegrationEvent(
    Guid OrderId,
    long OrderNumber,
    Guid RecipientUserId,
    string RecipientRole,
    string Status,
    string? ServiceName) : IntegrationEvent;
