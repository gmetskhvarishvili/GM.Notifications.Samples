using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Domain.Preferences;
using GM.Notifications.Sample.Domain.SeedWork;

namespace GM.Notifications.Sample.Application.Notifications.Dispatch;

/// <summary>Reads the dispatcher's recipient data from this service's own tables; nothing calls Identity.</summary>
public sealed class RecipientStore(IUnitOfWork unitOfWork) : INotificationRecipientStore
{
    public async Task<UserContact?> GetContactAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await unitOfWork.UserContactRepository.FirstOrDefaultAsync(c => c.UserId == userId, true, null, cancellationToken);

    public async Task<IReadOnlyList<UserDevice>> GetDevicesAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await unitOfWork.UserDeviceRepository.FindAsync(d => d.UserId == userId, true, null, cancellationToken);

    public async Task<IReadOnlyList<NotificationPreference>> GetPreferencesAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await unitOfWork.NotificationPreferenceRepository.FindAsync(p => p.UserId == userId, true, null, cancellationToken);
}
