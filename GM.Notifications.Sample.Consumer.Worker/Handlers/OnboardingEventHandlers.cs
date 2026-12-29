using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Sample.Application.Events.Onboarding;

namespace GM.Notifications.Sample.Consumer.Worker.Handlers;

/// <summary>Ingest only: the inbox worker tells the applicant.</summary>
public sealed class SpecialistApplicationDecidedHandler(IInboxProcessor inbox)
{
    public Task Handle(SpecialistApplicationDecidedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}
