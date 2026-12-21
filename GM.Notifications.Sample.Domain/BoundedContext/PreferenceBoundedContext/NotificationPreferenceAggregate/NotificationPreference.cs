using GM.EntityFramework.Domain.Abstractions;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;

namespace GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.NotificationPreferenceAggregate;

public sealed class NotificationPreference : GM.Notifications.Domain.Preferences.NotificationPreference, IAggregateRoot
{
    private NotificationPreference()
    {
    }

    private NotificationPreference(Guid userId, string category, NotificationChannel channel, bool enabled, DateTime nowUtc)
        : base(userId, category, channel, enabled, nowUtc)
    {
    }

    public static NotificationPreference Create(Guid userId, string category, NotificationChannel channel, bool enabled, DateTime nowUtc) =>
        new(userId, category, channel, enabled, nowUtc);
}
