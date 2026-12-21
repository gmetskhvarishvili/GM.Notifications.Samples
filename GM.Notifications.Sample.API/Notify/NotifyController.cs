using Asp.Versioning;
using GM.API.Controllers;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Application.Notifications;
using GM.Notifications.Sample.Application.Notifications.Commands.Notify;
using Microsoft.AspNetCore.Mvc;

namespace GM.Notifications.Sample.API.Notify;

/// <summary>
/// Development only: runs a notification through the dispatcher as a business event would, to try categories,
/// preferences and templates. Answers 404 outside the Development environment.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notifications/notify")]
public sealed class NotifyController(IWebHostEnvironment environment) : BaseController
{
    /// <summary>
    /// Notify a user: which channels were queued, and which skipped and why
    /// </summary>
    [HttpPost(Name = nameof(Notify))]
    [ProducesResponseType(typeof(DispatchResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Notify([FromBody] NotifyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!environment.IsDevelopment()) return NotFound();

        NotificationChannel? channel = null;
        if (request.Channel is not null)
        {
            if (!ChannelNames.TryParse(request.Channel, out var parsed)) return BadRequest($"Unknown channel '{request.Channel}'.");
            channel = parsed;
        }

        var result = await Mediator.Send(new DispatchNotificationCommand(
            new NotificationRequest(request.UserId, request.Category, request.TemplateKey)
            {
                Data = request.Data ?? new Dictionary<string, string>(),
                Channel = channel,
                Destination = request.Destination,
                CorrelationId = request.CorrelationId,
            }), cancellationToken);
        return Ok(result);
    }
}

/// <summary>A notification for a user: category, template, the template's data, and for mandatory messages optionally the channel and destination.</summary>
public sealed record NotifyRequest(
    Guid UserId,
    string Category,
    string TemplateKey,
    IReadOnlyDictionary<string, string>? Data = null,
    string? Channel = null,
    string? Destination = null,
    string? CorrelationId = null);
