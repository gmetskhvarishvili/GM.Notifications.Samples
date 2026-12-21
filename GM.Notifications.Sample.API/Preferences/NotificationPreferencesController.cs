using Asp.Versioning;
using GM.API.Controllers;
using GM.Notifications.Sample.API.Authorization;
using GM.Notifications.Sample.Application.Preferences.Commands.UpdatePreferences;
using GM.Notifications.Sample.Application.Preferences.Queries.GetPreferences;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GM.Notifications.Sample.API.Preferences;

/// <summary>
/// The signed-in user's notification preferences. The user is always the one the access token belongs to.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize]
[Route("api/v{version:apiVersion}/notifications/preferences")]
public sealed class NotificationPreferencesController : BaseController
{
    /// <summary>
    /// The full category × channel matrix (stored values, else the category default) and, per channel, whether the
    /// user can receive it right now and why not
    /// </summary>
    [HttpGet(Name = nameof(GetPreferences))]
    [ProducesResponseType(typeof(PreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPreferences(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return Ok(await Mediator.Send(new GetPreferencesQuery(userId), cancellationToken));
    }

    /// <summary>
    /// Change some preferences; cells not listed keep their value. Turning WhatsApp on records the WhatsApp opt-in.
    /// Returns the updated matrix
    /// </summary>
    [HttpPut(Name = nameof(UpdatePreferences))]
    [ProducesResponseType(typeof(PreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdatePreferencesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (User.GetUserId() is not { } userId) return Unauthorized();

        var changes = (request.Preferences ?? []).Select(p => new PreferenceChange(p.Category, p.Channel, p.Enabled)).ToList();
        await Mediator.Send(new UpdatePreferencesCommand(userId, changes), cancellationToken);
        return Ok(await Mediator.Send(new GetPreferencesQuery(userId), cancellationToken));
    }
}

/// <summary>The preferences to change.</summary>
public sealed record UpdatePreferencesRequest(IReadOnlyList<PreferenceChangeRequest>? Preferences);

/// <summary>One cell of the matrix: a category, a channel (push, email, sms, whatsapp) and whether it is on.</summary>
public sealed record PreferenceChangeRequest(string Category, string Channel, bool Enabled);
