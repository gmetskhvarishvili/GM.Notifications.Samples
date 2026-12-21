using GM.EntityFramework.Domain.Abstractions;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;

namespace GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.SkippedNotificationAggregate;

public sealed class SkippedNotification : GM.Notifications.Domain.Preferences.SkippedNotification, IAggregateRoot
{
    private SkippedNotification()
    {
    }

    private SkippedNotification(Guid userId, string category, NotificationChannel channel, string templateKey, string reason, string? correlationId, DateTime nowUtc)
        : base(userId, category, channel, templateKey, reason, correlationId, nowUtc)
    {
    }

    public static SkippedNotification Create(Guid userId, string category, NotificationChannel channel, string templateKey, string reason, string? correlationId, DateTime nowUtc) =>
        new(userId, category, channel, templateKey, reason, correlationId, nowUtc);
}
