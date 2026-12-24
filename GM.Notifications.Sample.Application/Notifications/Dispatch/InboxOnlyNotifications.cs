using System.Text.Json;
using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;
using GM.Notifications.Sample.Domain.SeedWork;
using PushNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate.PushNotification;

namespace GM.Notifications.Sample.Application.Notifications.Dispatch;

/// <summary>
/// Puts a notification in the user's list in the app without pushing it. The list is made of push notifications, so this
/// is one that has no device and is already failed: the push worker never picks it up. Adds only; the caller saves.
/// </summary>
public sealed class InboxOnlyNotifications(
    INotificationRecipientStore recipients, INotificationTemplateRenderer renderer, IUnitOfWork unitOfWork, TimeProvider time)
{
    public const string FailureReason = "inbox_only";

    public async Task AddAsync(NotificationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var contact = await recipients.GetContactAsync(request.UserId, cancellationToken);
        var language = NotificationLanguages.IsSupported(contact?.Language) ? contact!.Language : NotificationLanguages.Georgian;
        var content = renderer.Render(request.TemplateKey, NotificationChannel.Push, language, request.Data)
                      ?? renderer.Render(request.TemplateKey, NotificationChannel.Push, NotificationLanguages.Georgian, request.Data)
                      ?? throw new InvalidOperationException($"Template '{request.TemplateKey}' has no push texts.");

        var data = JsonSerializer.Serialize(new Dictionary<string, string?> { ["category"] = request.Category, ["url"] = content.Url });
        var entry = PushNotification.Create(
            string.Empty, content.Title ?? string.Empty, content.Body, 0, data, null, request.CorrelationId, request.UserId);
        entry.SetOrigin(request.Category, request.TemplateKey);
        entry.MarkPermanentlyFailed(FailureReason, time.GetUtcNow().UtcDateTime);
        await unitOfWork.PushNotificationRepository.AddAsync(entry, cancellationToken);
    }
}
