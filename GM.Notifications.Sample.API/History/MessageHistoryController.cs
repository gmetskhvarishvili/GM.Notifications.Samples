using Asp.Versioning;
using GM.API.Controllers;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Application.Notifications.Queries.GetSentMessages;
using Microsoft.AspNetCore.Mvc;

namespace GM.Notifications.Sample.API.History;

/// <summary>
/// The emails and SMS that went out, without their text, which holds sign-in and password codes. It trusts its caller, so a
/// gateway in front has to check that the caller is staff.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notifications")]
public sealed class MessageHistoryController : BaseController
{
    /// <summary>
    /// The emails that were sent or tried, newest first, without their text
    /// </summary>
    [HttpGet("emails/history", Name = nameof(GetEmailHistory))]
    [ProducesResponseType(typeof(GetSentMessagesResult), StatusCodes.Status200OK)]
    public Task<IActionResult> GetEmailHistory([FromQuery] MessageHistoryRequest request, CancellationToken cancellationToken) =>
        HistoryAsync(NotificationChannel.Email, request, cancellationToken);

    /// <summary>
    /// The SMS that were sent or tried, newest first, without their text
    /// </summary>
    [HttpGet("smses/history", Name = nameof(GetSmsHistory))]
    [ProducesResponseType(typeof(GetSentMessagesResult), StatusCodes.Status200OK)]
    public Task<IActionResult> GetSmsHistory([FromQuery] MessageHistoryRequest request, CancellationToken cancellationToken) =>
        HistoryAsync(NotificationChannel.Sms, request, cancellationToken);

    private async Task<IActionResult> HistoryAsync(
        NotificationChannel channel, MessageHistoryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Ok(await Mediator.Send(
            new GetSentMessagesQuery(channel, request.Recipient, request.UserId, request.Status, request.CreatedFrom, request.CreatedTo,
                request.Page, request.PageSize), cancellationToken));
    }
}

/// <summary>Which messages to list; everything is optional.</summary>
public sealed class MessageHistoryRequest
{
    /// <summary>Part of the email address or phone number.</summary>
    public string? Recipient { get; set; }
    public Guid? UserId { get; set; }

    /// <summary>1 pending, 2 sent, 3 failed, 4 cancelled.</summary>
    public NotificationStatus? Status { get; set; }

    /// <summary>From this time on (UTC).</summary>
    public DateTime? CreatedFrom { get; set; }

    /// <summary>Before this time (UTC).</summary>
    public DateTime? CreatedTo { get; set; }
    public int Page { get; set; } = 1;

    /// <summary>At most 100.</summary>
    public int PageSize { get; set; } = GetSentMessagesQuery.DefaultPageSize;
}
