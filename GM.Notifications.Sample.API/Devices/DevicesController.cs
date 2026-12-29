using Asp.Versioning;
using GM.API.Controllers;
using GM.Notifications.Sample.API.Authorization;
using GM.Notifications.Sample.Application.Devices.Commands.DeleteDevice;
using GM.Notifications.Sample.Application.Devices.Commands.UpsertDevice;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GM.Notifications.Sample.API.Devices;

/// <summary>
/// The signed-in user's app installs, which receive their push notifications. The app calls PUT on every start and
/// whenever its push token or OS permission changes, and DELETE on logout.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize]
[Route("api/v{version:apiVersion}/notifications/devices")]
public sealed class DevicesController : BaseController
{
    /// <summary>
    /// Register or refresh this install (by deviceId). A push token another install held moves to this one
    /// </summary>
    [HttpPut(Name = nameof(UpsertDevice))]
    [ProducesResponseType(typeof(UpsertDeviceResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpsertDevice([FromBody] UpsertDeviceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (User.GetUserId() is not { } userId) return Unauthorized();

        var result = await Mediator.Send(new UpsertDeviceCommand(
            userId, request.DeviceId, request.Platform, request.PushToken, request.OsPermission, request.AppVersion), cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Stop pushes to this install (logout). Succeeds whether or not it was registered
    /// </summary>
    [HttpDelete("{deviceId}", Name = nameof(DeleteDevice))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteDevice(string deviceId, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        await Mediator.Send(new DeleteDeviceCommand(userId, deviceId), cancellationToken);
        return NoContent();
    }
}

/// <summary>
/// An app install: its stable client-generated id, platform (ios or android), Firebase push token (null when there is
/// none yet), OS notification permission (granted, denied or undetermined) and app version.
/// </summary>
public sealed record UpsertDeviceRequest(
    string DeviceId,
    string Platform,
    string? PushToken,
    string OsPermission,
    string? AppVersion);
