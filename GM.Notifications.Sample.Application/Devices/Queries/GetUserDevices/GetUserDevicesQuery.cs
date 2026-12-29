using GM.Mediator.Contracts;
using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Sample.Application.Devices.Commands.UpsertDevice;

namespace GM.Notifications.Sample.Application.Devices.Queries.GetUserDevices;

/// <summary>The app installs of a user, the one used last first.</summary>
public sealed record GetUserDevicesQuery(Guid UserId) : IRequest<IReadOnlyList<UserDeviceDto>>;

/// <summary>An app install, without its push token: whoever has that can push to the phone.</summary>
/// <param name="Platform">ios or android.</param>
/// <param name="OsPermission">What the phone's own setting says: granted, denied or undetermined.</param>
/// <param name="CanReceivePush">Whether a push can reach it now.</param>
public sealed record UserDeviceDto(
    Guid Id, string Platform, string? AppVersion, string OsPermission, bool CanReceivePush, DateTime LastSeenAtUtc);

public sealed class GetUserDevicesQueryHandler(INotificationRecipientStore recipients)
    : IRequestHandler<GetUserDevicesQuery, IReadOnlyList<UserDeviceDto>>
{
    public async Task<IReadOnlyList<UserDeviceDto>> Handle(GetUserDevicesQuery request, CancellationToken cancellationToken) =>
        (await recipients.GetDevicesAsync(request.UserId, cancellationToken))
        .OrderByDescending(d => d.LastSeenAtUtc)
        .Select(d => new UserDeviceDto(
            d.Id,
            DeviceValues.Platforms.First(p => p.Value == d.Platform).Key,
            d.AppVersion,
            DeviceValues.Permissions.First(p => p.Value == d.OsPermission).Key,
            d.CanReceivePush,
            d.LastSeenAtUtc))
        .ToList();
}
