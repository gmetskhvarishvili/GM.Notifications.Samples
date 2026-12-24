using GM.Mediator.Contracts;
using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Sample.Application.Events.Orders;
using GM.Notifications.Sample.Application.Notifications;
using GM.Notifications.Sample.Application.Notifications.Commands.Notify;

namespace GM.Notifications.Sample.Worker.InboxHandlers;

/// <summary>
/// Tells the customer or the specialist what happened to an order: a push to their phones, and always an entry in their
/// list in the app.
/// </summary>
public sealed class OrderStatusChangedInboxHandler(IMediator mediator, ILogger<OrderStatusChangedInboxHandler> logger)
    : IInboxHandler<OrderStatusChangedIntegrationEvent>
{
    public async Task HandleAsync(OrderStatusChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (NotificationTemplateKeys.ForOrder(integrationEvent.RecipientRole, integrationEvent.Status) is not { } templateKey)
        {
            // A newer publisher: retrying wouldn't help.
            logger.LogWarning("Nothing to say about order status {Status} to a {RecipientRole}.",
                integrationEvent.Status, integrationEvent.RecipientRole);
            return;
        }

        await mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(integrationEvent.RecipientUserId, NotificationCategories.OrderUpdates, templateKey)
            {
                Data = new Dictionary<string, string>
                {
                    ["orderId"] = integrationEvent.OrderId.ToString(),
                    ["number"] = integrationEvent.OrderNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["service"] = integrationEvent.ServiceName ?? string.Empty,
                },
                CorrelationId = integrationEvent.EventId.ToString(),
            }) { AlwaysInInbox = true }, cancellationToken);
    }
}
