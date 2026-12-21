using GM.Mediator.Contracts;
using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Dispatching.Eligibility;
using GM.Notifications.Dispatching.Services;
using GM.Notifications.Sample.Application.Notifications;

namespace GM.Notifications.Sample.Application.Preferences.Queries.GetPreferences;

/// <summary>The current user's full category × channel matrix with effective values, and per-channel eligibility.</summary>
public sealed record GetPreferencesQuery(Guid UserId) : IRequest<PreferencesDto>;

public sealed record PreferencesDto(
    IReadOnlyDictionary<string, ChannelEligibilityDto> Channels,
    IReadOnlyList<PreferenceDto> Preferences);

public sealed record ChannelEligibilityDto(bool Eligible, string? Reason);

/// <param name="IsDefault">True when the user never set it and the category default applies.</param>
public sealed record PreferenceDto(string Category, string Channel, bool Enabled, bool IsDefault);

public sealed class GetPreferencesQueryHandler(INotificationRecipientStore recipients, PreferenceResolver resolver)
    : IRequestHandler<GetPreferencesQuery, PreferencesDto>
{
    public async Task<PreferencesDto> Handle(GetPreferencesQuery request, CancellationToken cancellationToken)
    {
        var contact = await recipients.GetContactAsync(request.UserId, cancellationToken);
        var devices = await recipients.GetDevicesAsync(request.UserId, cancellationToken);
        var stored = await recipients.GetPreferencesAsync(request.UserId, cancellationToken);

        var channels = ChannelEligibility.EvaluateAll(contact, devices)
            .ToDictionary(e => ChannelNames.ToName(e.Key), e => new ChannelEligibilityDto(e.Value.Eligible, e.Value.Reason));

        var preferences = resolver.ResolveMatrix(stored)
            .Select(p => new PreferenceDto(p.Category, ChannelNames.ToName(p.Channel), p.Enabled, p.IsDefault))
            .ToList();

        return new PreferencesDto(channels, preferences);
    }
}
