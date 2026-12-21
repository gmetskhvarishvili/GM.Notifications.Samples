using FluentValidation;
using GM.Mediator.Contracts;
using GM.Notifications.Dispatching.Categories;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Application.Notifications;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.NotificationPreferenceAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate;
using GM.Notifications.Sample.Domain.SeedWork;

namespace GM.Notifications.Sample.Application.Preferences.Commands.UpdatePreferences;

/// <summary>
/// Partial update of the current user's preferences: only the listed cells change. Turning WhatsApp on for any
/// category records the WhatsApp opt-in (with its time) on the user's contact.
/// </summary>
public sealed record UpdatePreferencesCommand(Guid UserId, IReadOnlyList<PreferenceChange> Changes) : IRequest;

public sealed record PreferenceChange(string Category, string Channel, bool Enabled);

public sealed class UpdatePreferencesCommandValidator : AbstractValidator<UpdatePreferencesCommand>
{
    public UpdatePreferencesCommandValidator(NotificationCategoryRegistry categories)
    {
        RuleFor(x => x.Changes).NotEmpty();
        RuleForEach(x => x.Changes).ChildRules(change =>
        {
            change.RuleFor(c => c.Category)
                .Must(c => c is not null && categories.TryGet(c, out var definition) && !definition.Mandatory)
                .WithMessage("'{PropertyValue}' is not a notification category that can be changed.");
            change.RuleFor(c => c.Channel)
                .Must(c => ChannelNames.TryParse(c, out _))
                .WithMessage($"Channel must be one of: {ChannelNames.Push}, {ChannelNames.Email}, {ChannelNames.Sms}, {ChannelNames.WhatsApp}.");
        });
        RuleFor(x => x.Changes)
            .Must(changes => changes.Select(c => (c.Category, c.Channel)).Distinct().Count() == changes.Count)
            .When(x => x.Changes is not null)
            .WithMessage("Each category and channel may appear only once.");
    }
}

public sealed class UpdatePreferencesCommandHandler(IUnitOfWork unitOfWork, TimeProvider time)
    : IRequestHandler<UpdatePreferencesCommand>
{
    public async Task Handle(UpdatePreferencesCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var stored = await unitOfWork.NotificationPreferenceRepository.FindAsync(
            p => p.UserId == request.UserId, false, null, cancellationToken);

        foreach (var change in request.Changes)
        {
            if (!ChannelNames.TryParse(change.Channel, out var channel)) continue; // rejected by the validator
            var existing = stored.Find(p => p.Category == change.Category && p.Channel == channel);
            if (existing is null)
                await unitOfWork.NotificationPreferenceRepository.AddAsync(
                    NotificationPreference.Create(request.UserId, change.Category, channel, change.Enabled, now), cancellationToken);
            else
                existing.Set(change.Enabled, now);
        }

        if (request.Changes.Any(c => c.Enabled && c.Channel == ChannelNames.WhatsApp))
            await OptInToWhatsAppAsync(request.UserId, now, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task OptInToWhatsAppAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        var contact = await unitOfWork.UserContactRepository.FirstOrDefaultAsync(c => c.UserId == userId, false, null, cancellationToken);
        if (contact is null)
        {
            contact = UserContact.Create(userId, now);
            await unitOfWork.UserContactRepository.AddAsync(contact, cancellationToken);
        }

        contact.OptInToWhatsApp(now);
    }
}
