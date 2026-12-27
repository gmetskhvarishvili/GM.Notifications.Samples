using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Sample.Application.Events.Support;

namespace GM.Notifications.Sample.Consumer.Worker.Handlers;

/// <summary>Ingest only: the inbox worker tells whoever opened the ticket.</summary>
public sealed class SupportTicketUpdatedHandler(IInboxProcessor inbox)
{
    public Task Handle(SupportTicketUpdatedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}
