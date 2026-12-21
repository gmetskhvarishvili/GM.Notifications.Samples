using GM.EntityFramework.Domain.Abstractions;

namespace GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate;

public sealed class PushNotification : GM.Notifications.Domain.Entities.PushNotification, IAggregateRoot
{
    private PushNotification()
    {
    }

    private PushNotification(
        string deviceToken,
        string title,
        string body,
        int maxRetries,
        string? data,
        DateTime? scheduledAtUtc,
        string? correlationId,
        Guid? userId)
        : base(deviceToken, title, body, maxRetries, data, scheduledAtUtc, correlationId, userId)
    {
    }

    public static PushNotification Create(
        string deviceToken,
        string title,
        string body,
        int maxRetries,
        string? data = null,
        DateTime? scheduledAtUtc = null,
        string? correlationId = null,
        Guid? userId = null) =>
        new(deviceToken, title, body, maxRetries, data, scheduledAtUtc, correlationId, userId);
}
