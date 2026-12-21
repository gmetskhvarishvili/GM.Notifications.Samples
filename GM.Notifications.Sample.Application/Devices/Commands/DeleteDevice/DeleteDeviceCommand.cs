using GM.Mediator.Contracts;
using GM.Notifications.Sample.Domain.SeedWork;

namespace GM.Notifications.Sample.Application.Devices.Commands.DeleteDevice;

/// <summary>
/// Removes one of a user's devices (logout on the device, or its session revoked). Returns false when the user has no
/// such device, so repeating it is harmless.
/// </summary>
public sealed record DeleteDeviceCommand(Guid UserId, string DeviceId) : IRequest<bool>;

public sealed class DeleteDeviceCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeleteDeviceCommand, bool>
{
    public async Task<bool> Handle(DeleteDeviceCommand request, CancellationToken cancellationToken)
    {
        var device = await unitOfWork.UserDeviceRepository.FirstOrDefaultAsync(
            d => d.UserId == request.UserId && d.DeviceId == request.DeviceId, false, null, cancellationToken);
        if (device is null) return false;

        unitOfWork.UserDeviceRepository.Remove(device);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
