using FluentValidation;
using GM.Mediator.Contracts;
using GM.Notifications.Domain.Preferences;
using UserDevice = GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserDeviceAggregate.UserDevice;
using GM.Notifications.Sample.Domain.SeedWork;

namespace GM.Notifications.Sample.Application.Devices.Commands.UpsertDevice;

/// <summary>
/// Registers or refreshes one of the current user's app installs, by (user, deviceId), and marks it seen. A push token
/// held by another device row moves to this one: the token identifies the install, so its old row is stale.
/// </summary>
public sealed record UpsertDeviceCommand(
    Guid UserId,
    string DeviceId,
    string Platform,
    string? PushToken,
    string OsPermission,
    string? AppVersion) : IRequest<UpsertDeviceResult>;

public sealed record UpsertDeviceResult(Guid Id, bool Created);

/// <summary>The wire values of <see cref="DevicePlatform"/> and <see cref="PushPermissionStatus"/>.</summary>
public static class DeviceValues
{
    public static readonly IReadOnlyDictionary<string, DevicePlatform> Platforms = new Dictionary<string, DevicePlatform>(StringComparer.Ordinal)
    {
        ["ios"] = DevicePlatform.Ios,
        ["android"] = DevicePlatform.Android,
    };

    public static readonly IReadOnlyDictionary<string, PushPermissionStatus> Permissions = new Dictionary<string, PushPermissionStatus>(StringComparer.Ordinal)
    {
        ["granted"] = PushPermissionStatus.Granted,
        ["denied"] = PushPermissionStatus.Denied,
        ["undetermined"] = PushPermissionStatus.Undetermined,
    };
}

public sealed class UpsertDeviceCommandValidator : AbstractValidator<UpsertDeviceCommand>
{
    public UpsertDeviceCommandValidator()
    {
        RuleFor(x => x.DeviceId).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Platform).Must(p => p is not null && DeviceValues.Platforms.ContainsKey(p))
            .WithMessage("Platform must be 'ios' or 'android'.");
        RuleFor(x => x.OsPermission).Must(p => p is not null && DeviceValues.Permissions.ContainsKey(p))
            .WithMessage("OsPermission must be 'granted', 'denied' or 'undetermined'.");
        RuleFor(x => x.PushToken).MaximumLength(512);
        RuleFor(x => x.AppVersion).MaximumLength(32);
    }
}

public sealed class UpsertDeviceCommandHandler(IUnitOfWork unitOfWork, TimeProvider time)
    : IRequestHandler<UpsertDeviceCommand, UpsertDeviceResult>
{
    public async Task<UpsertDeviceResult> Handle(UpsertDeviceCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var platform = DeviceValues.Platforms[request.Platform];
        var permission = DeviceValues.Permissions[request.OsPermission];
        var token = string.IsNullOrWhiteSpace(request.PushToken) ? null : request.PushToken;

        UpsertDeviceResult result = null!;
        // Two saves in one transaction: the token is unique, so it is released from its old row before this row takes it.
        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (token is not null)
            {
                var holders = await unitOfWork.UserDeviceRepository.FindAsync(
                    d => d.PushToken == token && !(d.UserId == request.UserId && d.DeviceId == request.DeviceId),
                    false, null, cancellationToken);
                foreach (var holder in holders) holder.ClearPushToken();
                if (holders.Count > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            var device = await unitOfWork.UserDeviceRepository.FirstOrDefaultAsync(
                d => d.UserId == request.UserId && d.DeviceId == request.DeviceId, false, null, cancellationToken);
            if (device is null)
            {
                device = UserDevice.Create(request.UserId, request.DeviceId, platform, token, permission, request.AppVersion, now);
                await unitOfWork.UserDeviceRepository.AddAsync(device, cancellationToken);
                result = new UpsertDeviceResult(device.Id, Created: true);
            }
            else
            {
                device.Update(platform, token, permission, request.AppVersion, now);
                result = new UpsertDeviceResult(device.Id, Created: false);
            }
        }, cancellationToken);

        return result;
    }
}
