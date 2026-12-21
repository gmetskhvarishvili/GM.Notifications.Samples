using GM.EntityFramework.Domain.Abstractions;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;

namespace GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserDeviceAggregate;

public sealed class UserDevice : GM.Notifications.Domain.Preferences.UserDevice, IAggregateRoot
{
    private UserDevice()
    {
    }

    private UserDevice(Guid userId, string deviceId, DevicePlatform platform, string? pushToken, PushPermissionStatus osPermission, string? appVersion, DateTime nowUtc)
        : base(userId, deviceId, platform, pushToken, osPermission, appVersion, nowUtc)
    {
    }

    public static UserDevice Create(Guid userId, string deviceId, DevicePlatform platform, string? pushToken, PushPermissionStatus osPermission, string? appVersion, DateTime nowUtc) =>
        new(userId, deviceId, platform, pushToken, osPermission, appVersion, nowUtc);
}
