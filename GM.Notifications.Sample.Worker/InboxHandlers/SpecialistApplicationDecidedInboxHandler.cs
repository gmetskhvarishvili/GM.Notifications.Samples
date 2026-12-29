using GM.Mediator.Contracts;
using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Sample.Application.Events.Onboarding;
using GM.Notifications.Sample.Application.Notifications;
using GM.Notifications.Sample.Application.Notifications.Commands.Notify;

namespace GM.Notifications.Sample.Worker.InboxHandlers;

/// <summary>
/// Tells someone who applied to become a specialist what was decided: a push to their phones, and always an entry in
/// their list in the app. The app shows the reason of a rejection.
/// </summary>
public sealed class SpecialistApplicationDecidedInboxHandler(
    IMediator mediator, ILogger<SpecialistApplicationDecidedInboxHandler> logger)
    : IInboxHandler<SpecialistApplicationDecidedIntegrationEvent>
{
    public async Task HandleAsync(SpecialistApplicationDecidedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (NotificationTemplateKeys.ForSpecialistApplication(integrationEvent.Status) is not { } templateKey)
        {
            // A newer publisher: retrying wouldn't help.
            logger.LogWarning("Nothing to say about specialist application status {Status}.", integrationEvent.Status);
            return;
        }

        await mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(integrationEvent.RecipientUserId, NotificationCategories.Support, templateKey)
            {
                Data = new Dictionary<string, string> { ["applicationId"] = integrationEvent.ApplicationId.ToString() },
                CorrelationId = integrationEvent.EventId.ToString(),
            }) { AlwaysInInbox = true }, cancellationToken);
    }
}
