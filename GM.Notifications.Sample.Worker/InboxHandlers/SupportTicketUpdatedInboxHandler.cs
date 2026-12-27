using GM.Mediator.Contracts;
using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Sample.Application.Events.Support;
using GM.Notifications.Sample.Application.Notifications;
using GM.Notifications.Sample.Application.Notifications.Commands.Notify;

namespace GM.Notifications.Sample.Worker.InboxHandlers;

/// <summary>
/// Tells whoever opened a support ticket that it was answered or closed: a push to their phones, and always an entry in
/// their list in the app.
/// </summary>
public sealed class SupportTicketUpdatedInboxHandler(IMediator mediator, ILogger<SupportTicketUpdatedInboxHandler> logger)
    : IInboxHandler<SupportTicketUpdatedIntegrationEvent>
{
    public async Task HandleAsync(SupportTicketUpdatedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (NotificationTemplateKeys.ForSupport(integrationEvent.Status) is not { } templateKey)
        {
            // A newer publisher: retrying wouldn't help.
            logger.LogWarning("Nothing to say about support ticket status {Status}.", integrationEvent.Status);
            return;
        }

        await mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(integrationEvent.RecipientUserId, NotificationCategories.Support, templateKey)
            {
                Data = new Dictionary<string, string>
                {
                    ["ticketId"] = integrationEvent.TicketId.ToString(),
                    ["number"] = integrationEvent.TicketNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
                },
                CorrelationId = integrationEvent.EventId.ToString(),
            }) { AlwaysInInbox = true }, cancellationToken);
    }
}
