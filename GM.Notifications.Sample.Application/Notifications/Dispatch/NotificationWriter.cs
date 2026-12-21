using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Options;
using GM.Notifications.Sample.Domain.SeedWork;
using EmailNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.EmailNotificationAggregate.EmailNotification;
using PushNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate.PushNotification;
using SkippedNotification = GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.SkippedNotificationAggregate.SkippedNotification;
using SmsNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.SmsNotificationAggregate.SmsNotification;
using WhatsAppNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.WhatsAppNotificationAggregate.WhatsAppNotification;

namespace GM.Notifications.Sample.Application.Notifications.Dispatch;

/// <summary>
/// Turns the dispatcher's decisions into Pending rows in the channel tables (the channel workers deliver them, with
/// retry) and skip records. Adds only; the caller's <see cref="IUnitOfWork.SaveChangesAsync"/> commits them.
/// </summary>
public sealed class NotificationWriter(IUnitOfWork unitOfWork, NotificationOptions options) : INotificationWriter
{
    public async Task EnqueueAsync(QueuedNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var content = notification.Content;

        switch (notification.Channel)
        {
            case NotificationChannel.Email:
                var email = EmailNotification.Create(notification.Destination, content.Subject ?? string.Empty, content.Body,
                    content.IsHtml, options.MaxRetries, null, notification.CorrelationId, UserIdOrNull(notification.UserId));
                email.SetOrigin(notification.Category, notification.TemplateKey);
                await unitOfWork.EmailNotificationRepository.AddAsync(email, cancellationToken);
                break;

            case NotificationChannel.Sms:
                var sms = SmsNotification.Create(notification.Destination, content.Body, options.MaxRetries, null,
                    notification.CorrelationId, UserIdOrNull(notification.UserId));
                sms.SetOrigin(notification.Category, notification.TemplateKey);
                await unitOfWork.SmsNotificationRepository.AddAsync(sms, cancellationToken);
                break;

            case NotificationChannel.WhatsApp:
                var whatsApp = WhatsAppNotification.Create(notification.Destination,
                    content.WhatsAppTemplateName ?? throw new InvalidOperationException($"Template '{notification.TemplateKey}' has no WhatsApp template name."),
                    content.Language, content.WhatsAppParameters, options.MaxRetries, null, notification.CorrelationId,
                    UserIdOrNull(notification.UserId));
                whatsApp.SetOrigin(notification.Category, notification.TemplateKey);
                await unitOfWork.WhatsAppNotificationRepository.AddAsync(whatsApp, cancellationToken);
                break;

            case NotificationChannel.Push:
                var push = PushNotification.Create(notification.Destination, content.Title ?? string.Empty, content.Body,
                    options.MaxRetries, notification.PushData, null, notification.CorrelationId, UserIdOrNull(notification.UserId));
                push.SetOrigin(notification.Category, notification.TemplateKey);
                await unitOfWork.PushNotificationRepository.AddAsync(push, cancellationToken);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(notification), notification.Channel, "Not a user-facing channel.");
        }
    }

    // Account messages for someone not yet known here (an OTP before sign-up) are dispatched for Guid.Empty.
    private static Guid? UserIdOrNull(Guid userId) => userId == Guid.Empty ? null : userId;

    public async Task RecordSkippedAsync(GM.Notifications.Domain.Preferences.SkippedNotification skipped, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(skipped);
        await unitOfWork.SkippedNotificationRepository.AddAsync(
            SkippedNotification.Create(skipped.UserId, skipped.Category, skipped.Channel, skipped.TemplateKey,
                skipped.Reason, skipped.CorrelationId, skipped.CreatedAtUtc),
            cancellationToken);
    }
}
