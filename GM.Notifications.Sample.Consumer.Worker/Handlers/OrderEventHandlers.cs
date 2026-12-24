using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Sample.Application.Events.Orders;

namespace GM.Notifications.Sample.Consumer.Worker.Handlers;

/// <summary>Ingest only: the inbox worker tells the customer or the specialist.</summary>
public sealed class OrderStatusChangedHandler(IInboxProcessor inbox)
{
    public Task Handle(OrderStatusChangedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}
