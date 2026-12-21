using GM.Mediator.Contracts;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;
using GM.Notifications.Sample.Application.Notifications;
using NotificationPreference = GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.NotificationPreferenceAggregate.NotificationPreference;
using GM.Notifications.Sample.Domain.SeedWork;
using UserContact = GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate.UserContact;

namespace GM.Notifications.Sample.Application.Contacts.Commands;

// The commands the inbox handlers run to keep this service's copy of a user's contact details in step with Identity.
// Each is safe to run twice: they upsert, and deletes tolerate rows that are already gone. Events can arrive out of
// order, so a contact change older than the stored contact is ignored (last write wins on the event's time).

/// <summary>A user registered: store their contact details, unverified, without overwriting newer data.</summary>
public sealed record RegisterUserContactCommand(
    Guid UserId, string? Email, string? Phone, bool MarketingConsent, DateTime OccurredAtUtc) : IRequest;

/// <summary>Identity changed a user's email and/or phone, with their verification state.</summary>
public sealed record SyncUserContactCommand(
    Guid UserId, string? Email, bool EmailVerified, string? Phone, bool PhoneVerified, DateTime OccurredAtUtc) : IRequest;

/// <summary>A user confirmed an email (type 0) or phone number (1 by SMS, 2 by WhatsApp); <c>Subject</c> is the value.</summary>
public sealed record ConfirmUserContactCommand(Guid UserId, int ConfirmationType, string Subject, DateTime OccurredAtUtc) : IRequest;

public sealed record SetUserLanguageCommand(Guid UserId, string Language, DateTime OccurredAtUtc) : IRequest;

/// <summary>Deletes everything this service holds about a user: preferences, contact, devices, skip records, notifications.</summary>
public sealed record EraseUserDataCommand(Guid UserId) : IRequest;

public sealed class ContactCommandHandlers(IUnitOfWork unitOfWork, TimeProvider time) :
    IRequestHandler<RegisterUserContactCommand>,
    IRequestHandler<SyncUserContactCommand>,
    IRequestHandler<ConfirmUserContactCommand>,
    IRequestHandler<SetUserLanguageCommand>,
    IRequestHandler<EraseUserDataCommand>
{
    public async Task Handle(RegisterUserContactCommand request, CancellationToken cancellationToken)
    {
        var (contact, created) = await GetOrCreateAsync(request.UserId, request.OccurredAtUtc, cancellationToken);
        // Registration is the first event about a user; anything already stored came from a later one.
        if (contact.Email is null && request.Email is not null) contact.SetEmail(request.Email, verified: false, request.OccurredAtUtc);
        if (contact.Phone is null && request.Phone is not null) contact.SetPhone(request.Phone, verified: false, request.OccurredAtUtc);

        if (request.MarketingConsent && created)
        {
            // Marketing consent given at sign-up opts the user in to promotions where the defaults matter most.
            foreach (var channel in new[] { NotificationChannel.Push, NotificationChannel.Email })
            {
                var exists = await unitOfWork.NotificationPreferenceRepository.ExistsAsync(
                    p => p.UserId == request.UserId && p.Category == NotificationCategories.Promotions && p.Channel == channel,
                    cancellationToken);
                if (!exists)
                    await unitOfWork.NotificationPreferenceRepository.AddAsync(
                        NotificationPreference.Create(request.UserId, NotificationCategories.Promotions, channel, true, request.OccurredAtUtc),
                        cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(SyncUserContactCommand request, CancellationToken cancellationToken)
    {
        var (contact, created) = await GetOrCreateAsync(request.UserId, request.OccurredAtUtc, cancellationToken);
        if (!created && request.OccurredAtUtc < contact.UpdatedAtUtc) return; // a newer change is already stored

        contact.SetEmail(request.Email, request.EmailVerified, request.OccurredAtUtc);
        contact.SetPhone(request.Phone, request.PhoneVerified, request.OccurredAtUtc);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(ConfirmUserContactCommand request, CancellationToken cancellationToken)
    {
        var (contact, _) = await GetOrCreateAsync(request.UserId, request.OccurredAtUtc, cancellationToken);
        switch (request.ConfirmationType)
        {
            case 0:
                contact.SetEmail(request.Subject, verified: true, request.OccurredAtUtc);
                break;
            case 1:
            case 2:
                // Confirming by WhatsApp proves the number is reachable there, but is not consent to WhatsApp messages:
                // the opt-in comes only from the user turning WhatsApp on in their preferences.
                contact.SetPhone(request.Subject, verified: true, request.OccurredAtUtc);
                break;
            default:
                throw new InvalidOperationException($"Unknown confirmation type: {request.ConfirmationType}");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(SetUserLanguageCommand request, CancellationToken cancellationToken)
    {
        if (!NotificationLanguages.IsSupported(request.Language)) return; // unsupported: keep the current language
        var (contact, _) = await GetOrCreateAsync(request.UserId, request.OccurredAtUtc, cancellationToken);
        contact.SetLanguage(request.Language, time.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(EraseUserDataCommand request, CancellationToken cancellationToken)
    {
        var id = request.UserId;
        unitOfWork.NotificationPreferenceRepository.RemoveRange(await unitOfWork.NotificationPreferenceRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        unitOfWork.UserContactRepository.RemoveRange(await unitOfWork.UserContactRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        unitOfWork.UserDeviceRepository.RemoveRange(await unitOfWork.UserDeviceRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        unitOfWork.SkippedNotificationRepository.RemoveRange(await unitOfWork.SkippedNotificationRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        // The notification rows hold the user's addresses and message bodies (one-time codes included): hard-delete them.
        unitOfWork.EmailNotificationRepository.RemoveRange(await unitOfWork.EmailNotificationRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        unitOfWork.SmsNotificationRepository.RemoveRange(await unitOfWork.SmsNotificationRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        unitOfWork.WhatsAppNotificationRepository.RemoveRange(await unitOfWork.WhatsAppNotificationRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        unitOfWork.PushNotificationRepository.RemoveRange(await unitOfWork.PushNotificationRepository.FindAsync(x => x.UserId == id, false, null, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<(UserContact Contact, bool Created)> GetOrCreateAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var contact = await unitOfWork.UserContactRepository.FirstOrDefaultAsync(c => c.UserId == userId, false, null, cancellationToken);
        if (contact is not null) return (contact, false);

        contact = UserContact.Create(userId, nowUtc);
        await unitOfWork.UserContactRepository.AddAsync(contact, cancellationToken);
        return (contact, true);
    }
}
