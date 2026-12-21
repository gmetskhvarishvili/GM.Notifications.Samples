using GM.Notifications.Persistence.Configuration;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.NotificationPreferenceAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.SkippedNotificationAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserDeviceAggregate;

namespace GM.Notifications.Sample.Persistence.Configuration;

// The preferences, the local contact copy, the devices and the skipped-dispatch records share one schema.
internal static class PreferenceSchema
{
    public const string Name = "preferences";
}

public sealed class NotificationPreferenceConfiguration()
    : NotificationPreferenceConfiguration<NotificationPreference>(PreferenceSchema.Name, "NotificationPreferences");

public sealed class UserContactConfiguration()
    : UserContactConfiguration<UserContact>(PreferenceSchema.Name, "UserContacts");

public sealed class UserDeviceConfiguration()
    : UserDeviceConfiguration<UserDevice>(PreferenceSchema.Name, "UserDevices");

public sealed class SkippedNotificationConfiguration()
    : SkippedNotificationConfiguration<SkippedNotification>(PreferenceSchema.Name, "SkippedNotifications");
