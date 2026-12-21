using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Sample.Application.Events.Users;

namespace GM.Notifications.Sample.Consumer.Worker.Handlers;

// Ingest only, like the other consumer handlers: each stores the event in the inbox, and the inbox worker in
// GM.Notifications.Sample.Worker handles the row (InboxHandlers/NotificationInboxHandlers.cs). Nothing personal is
// logged: these events carry emails, phone numbers and device ids.

public sealed class SecurityAlertRaisedHandler(IInboxProcessor inbox)
{
    public Task Handle(SecurityAlertRaisedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}

public sealed class UserDeletedHandler(IInboxProcessor inbox)
{
    public Task Handle(UserDeletedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}

public sealed class UserContactChangedHandler(IInboxProcessor inbox)
{
    public Task Handle(UserContactChangedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}

public sealed class UserLanguageChangedHandler(IInboxProcessor inbox)
{
    public Task Handle(UserLanguageChangedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}

public sealed class SessionRevokedHandler(IInboxProcessor inbox)
{
    public Task Handle(SessionRevokedIntegrationEvent message, CancellationToken ct) =>
        inbox.IngestAsync(message, "GM.Notifications.Sample.Consumer.Worker", ct);
}
