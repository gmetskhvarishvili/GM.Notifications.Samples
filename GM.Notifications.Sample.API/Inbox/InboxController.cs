using Asp.Versioning;
using GM.API.Controllers;
using GM.Notifications.Sample.API.Authorization;
using GM.Notifications.Sample.Application.Pushes.Commands.MarkPushesRead;
using GM.Notifications.Sample.Application.Pushes.Queries.GetInbox;
using GM.Notifications.Sample.Application.Pushes.Queries.GetUnreadCount;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GM.Notifications.Sample.API.Inbox;

/// <summary>
/// The signed-in user's push notifications, for the list in the app. The user is always the one the access token
/// belongs to.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize]
[Route("api/v{version:apiVersion}/notifications/inbox")]
public sealed class InboxController : BaseController
{
    /// <summary>
    /// The user's push notifications, newest first. Paging metadata is in the X-Pagination header
    /// </summary>
    [HttpGet(Name = nameof(GetInbox))]
    [ProducesResponseType(typeof(IReadOnlyList<InboxNotificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetInbox(
        [FromQuery] int currentPage = 1,
        [FromQuery] int pageSize = GetInboxQuery.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();

        var result = await Mediator.Send(new GetInboxQuery(userId, currentPage, pageSize), cancellationToken);
        AddPaginationHeader(result.TotalCount, result.PageSize, result.Page,
            (result.TotalCount + result.PageSize - 1) / result.PageSize);
        return Ok(result.Items);
    }

    /// <summary>
    /// How many of the user's notifications are unread, for the mark on the app's bell
    /// </summary>
    [HttpGet("unread-count", Name = nameof(GetUnreadCount))]
    [ProducesResponseType(typeof(UnreadCountDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return Ok(await Mediator.Send(new GetUnreadCountQuery(userId), cancellationToken));
    }

    /// <summary>
    /// Mark one notification read. Repeating it is harmless
    /// </summary>
    [HttpPut("{id:guid}/read", Name = nameof(MarkRead))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        return await Mediator.Send(new MarkPushReadCommand(userId, id), cancellationToken) ? NoContent() : NotFound();
    }

    /// <summary>
    /// Mark all of the user's notifications read
    /// </summary>
    [HttpPut("read", Name = nameof(MarkAllRead))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId) return Unauthorized();
        await Mediator.Send(new MarkAllPushesReadCommand(userId), cancellationToken);
        return NoContent();
    }
}
