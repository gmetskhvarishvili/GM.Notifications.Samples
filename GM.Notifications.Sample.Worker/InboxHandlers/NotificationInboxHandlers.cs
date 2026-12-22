using GM.Mediator.Contracts;
using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Application.Contacts.Commands;
using GM.Notifications.Sample.Application.Devices.Commands.DeleteDevice;
using GM.Notifications.Sample.Application.Events.Otp;
using GM.Notifications.Sample.Application.Events.Users;
using GM.Notifications.Sample.Application.Notifications;
using GM.Notifications.Sample.Application.Notifications.Commands.Notify;

namespace GM.Notifications.Sample.Worker.InboxHandlers;

// The consumer worker ingests these events; GM.Messaging's inbox worker calls these handlers for them. Each runs in
// one transaction with marking the inbox row handled, so what it saves commits together with it. A failure rolls back
// and is retried with backoff, then dead-lettered (Messaging:Inbox settings). The inbox already skips an event it has
// handled; the commands are idempotent as well (upserts, tolerant deletes), so a replay changes nothing.
//
// Every message to a user goes through DispatchNotificationCommand (GM.Notifications.Dispatching). The account
// messages here are the mandatory category: they bypass preferences and go where the event says.

/// <summary>Stores the new user's contact details and sends the welcome email.</summary>
public sealed class UserRegisteredInboxHandler(IMediator mediator, IConfiguration configuration) : IInboxHandler<UserRegisteredIntegrationEvent>
{
    public async Task HandleAsync(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var email = integrationEvent.Email
                    ?? throw new InvalidOperationException("UserRegisteredIntegrationEvent.Email is required.");

        if (integrationEvent.UserId is { } userId)
        {
            var marketingType = configuration["Preferences:MarketingConsentType"];
            var marketingConsent = !string.IsNullOrEmpty(marketingType)
                                   && integrationEvent.Consents.Any(c => string.Equals(c.ConsentType, marketingType, StringComparison.OrdinalIgnoreCase));
            await mediator.Send(new RegisterUserContactCommand(
                userId, email, integrationEvent.PhoneNumber, marketingConsent, integrationEvent.OccurredAtUtc), cancellationToken);
        }

        await mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(integrationEvent.UserId ?? Guid.Empty, NotificationCategories.Account, NotificationTemplateKeys.Welcome)
            {
                Data = new Dictionary<string, string> { ["username"] = integrationEvent.Username ?? string.Empty },
                Channel = NotificationChannel.Email,
                Destination = email,
                CorrelationId = integrationEvent.EventId.ToString(),
            }), cancellationToken);
    }
}

/// <summary>Marks the confirmed email or phone as verified and acknowledges it over the channel it was confirmed on.</summary>
public sealed class UserConfirmedInboxHandler(IMediator mediator) : IInboxHandler<UserConfirmedIntegrationEvent>
{
    public async Task HandleAsync(UserConfirmedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var subject = integrationEvent.Subject
                      ?? throw new InvalidOperationException("UserConfirmedIntegrationEvent.Subject is required.");

        // Identity's ConfirmationType: Email = 0, SMS = 1, WhatsApp = 2.
        var channel = integrationEvent.ConfirmationType switch
        {
            0 => NotificationChannel.Email,
            1 => NotificationChannel.Sms,
            2 => NotificationChannel.WhatsApp,
            _ => throw new InvalidOperationException($"Unknown confirmation type: {integrationEvent.ConfirmationType}"),
        };

        if (integrationEvent.UserId is { } userId)
            await mediator.Send(new ConfirmUserContactCommand(userId, integrationEvent.ConfirmationType, subject, integrationEvent.OccurredAtUtc), cancellationToken);

        await mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(integrationEvent.UserId ?? Guid.Empty, NotificationCategories.Account, NotificationTemplateKeys.ContactConfirmed)
            {
                Channel = channel,
                Destination = subject,
                CorrelationId = integrationEvent.EventId.ToString(),
            }), cancellationToken);
    }
}

/// <summary>Delivers a one-time code GM.OTP generated, over the channel it was requested on; the message holds the code.</summary>
public sealed class OtpGeneratedInboxHandler(IMediator mediator) : IInboxHandler<OtpGeneratedIntegrationEvent>
{
    public async Task HandleAsync(OtpGeneratedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        // GM.OTP passes on the requester's channel, numbered like Identity's ConfirmationType.
        var channel = integrationEvent.Channel switch
        {
            0 => NotificationChannel.Email,
            1 => NotificationChannel.Sms,
            2 => NotificationChannel.WhatsApp,
            _ => throw new InvalidOperationException($"Unknown OTP channel: {integrationEvent.Channel}"),
        };

        await mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(integrationEvent.UserId ?? Guid.Empty, NotificationCategories.Account, NotificationTemplateKeys.OtpCode)
            {
                Data = new Dictionary<string, string> { ["message"] = integrationEvent.Message },
                Channel = channel,
                Destination = integrationEvent.Destination,
                CorrelationId = integrationEvent.EventId.ToString(),
            }), cancellationToken);
    }
}

/// <summary>Tells the user about a security event on their account, by email.</summary>
public sealed class SecurityAlertRaisedInboxHandler(IMediator mediator) : IInboxHandler<SecurityAlertRaisedIntegrationEvent>
{
    public async Task HandleAsync(SecurityAlertRaisedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        // Subject is the user's email or phone. Mandatory messages go by email: to the subject when it is an email,
        // otherwise to the email on file (the dispatcher records no_destination when there is none).
        var destination = integrationEvent.Subject.Contains('@', StringComparison.Ordinal) ? integrationEvent.Subject : null;

        await mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(integrationEvent.UserId ?? Guid.Empty, NotificationCategories.Account, NotificationTemplateKeys.SecurityAlert)
            {
                Data = new Dictionary<string, string> { ["alertType"] = integrationEvent.AlertType },
                Destination = destination,
                CorrelationId = integrationEvent.EventId.ToString(),
            }), cancellationToken);
    }
}

/// <summary>Erases everything Notifications holds about a deleted user.</summary>
public sealed class UserDeletedInboxHandler(IMediator mediator) : IInboxHandler<UserDeletedIntegrationEvent>
{
    public Task HandleAsync(UserDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken) =>
        integrationEvent.UserId is { } userId
            ? mediator.Send(new EraseUserDataCommand(userId), cancellationToken)
            : throw new InvalidOperationException("UserDeletedIntegrationEvent.UserId is required.");
}

/// <summary>Updates the local copy of the user's email and phone.</summary>
public sealed class UserContactChangedInboxHandler(IMediator mediator) : IInboxHandler<UserContactChangedIntegrationEvent>
{
    public Task HandleAsync(UserContactChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken) =>
        integrationEvent.UserId is { } userId
            ? mediator.Send(new SyncUserContactCommand(userId, integrationEvent.Email, integrationEvent.EmailVerified,
                integrationEvent.Phone, integrationEvent.PhoneVerified, integrationEvent.OccurredAtUtc), cancellationToken)
            : throw new InvalidOperationException("UserContactChangedIntegrationEvent.UserId is required.");
}

/// <summary>Updates the language the user's notifications are rendered in.</summary>
public sealed class UserLanguageChangedInboxHandler(IMediator mediator) : IInboxHandler<UserLanguageChangedIntegrationEvent>
{
    public Task HandleAsync(UserLanguageChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken) =>
        integrationEvent.UserId is { } userId
            ? mediator.Send(new SetUserLanguageCommand(userId, integrationEvent.Language, integrationEvent.OccurredAtUtc), cancellationToken)
            : throw new InvalidOperationException("UserLanguageChangedIntegrationEvent.UserId is required.");
}

/// <summary>Stops pushes to an install whose session was revoked.</summary>
public sealed class SessionRevokedInboxHandler(IMediator mediator) : IInboxHandler<SessionRevokedIntegrationEvent>
{
    public async Task HandleAsync(SessionRevokedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var userId = integrationEvent.UserId
                     ?? throw new InvalidOperationException("SessionRevokedIntegrationEvent.UserId is required.");
        await mediator.Send(new DeleteDeviceCommand(userId, integrationEvent.DeviceId), cancellationToken);
    }
}
