using Asp.Versioning;
using GM.API.Controllers;
using GM.Notifications.Sample.Application.Devices.Queries.GetUserDevices;
using GM.Notifications.Sample.Application.Notifications.Commands.SendUserMessage;
using GM.Notifications.Sample.Application.Preferences.Queries.GetPreferences;
using Microsoft.AspNetCore.Mvc;

namespace GM.Notifications.Sample.API.Users;

/// <summary>
/// What staff see and send for one user. Like the other sending endpoints it trusts its caller, so a gateway in front has
/// to check that the caller is staff.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notifications/users/{id:guid}")]
public sealed class UserNotificationsController : BaseController
{
    /// <summary>
    /// Write to a user. They always find it in the app's list; a push goes out too, unless they turned support pushes off
    /// or have no phone that takes them
    /// </summary>
    [HttpPost("messages", Name = nameof(SendUserMessage))]
    [ProducesResponseType(typeof(SendUserMessageResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendUserMessage(
        Guid id, [FromBody] SendUserMessageRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Ok(await Mediator.Send(
            new SendUserMessageCommand(id, request.Title, request.Text, request.MessageId), cancellationToken));
    }

    /// <summary>
    /// A user's category × channel matrix and, per channel, whether they can receive it right now and why not
    /// </summary>
    [HttpGet("preferences", Name = nameof(GetUserNotificationPreferences))]
    [ProducesResponseType(typeof(PreferencesDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserNotificationPreferences(Guid id, CancellationToken cancellationToken) =>
        Ok(await Mediator.Send(new GetPreferencesQuery(id), cancellationToken));

    /// <summary>
    /// A user's app installs, the one used last first
    /// </summary>
    [HttpGet("devices", Name = nameof(GetUserDevices))]
    [ProducesResponseType(typeof(IReadOnlyList<UserDeviceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserDevices(Guid id, CancellationToken cancellationToken) =>
        Ok(await Mediator.Send(new GetUserDevicesQuery(id), cancellationToken));
}

/// <summary>A message to a user, shown exactly as written. MessageId is optional: sending the same one again does nothing.</summary>
public sealed record SendUserMessageRequest(string Title, string Text, Guid? MessageId = null);
