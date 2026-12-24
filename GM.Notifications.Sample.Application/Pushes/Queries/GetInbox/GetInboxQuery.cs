using System.Text.Json;
using GM.Mediator.Contracts;
using GM.Notifications.Sample.Domain.SeedWork;
using Microsoft.EntityFrameworkCore;

namespace GM.Notifications.Sample.Application.Pushes.Queries.GetInbox;

/// <summary>A page of the user's push notifications, newest first, each once however many devices it went to.</summary>
public sealed record GetInboxQuery(Guid UserId, int Page = 1, int PageSize = GetInboxQuery.DefaultPageSize) : IRequest<GetInboxResult>
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

public sealed record GetInboxResult(IReadOnlyList<InboxNotificationDto> Items, int TotalCount, int Page, int PageSize);

/// <summary>
/// A push notification as the user sees it. <c>ReadAtUtc</c> is null while it is unread. <c>Url</c> is the link the push
/// carries, which says what it is about: it ends in, for example, <c>orders/{id}</c>.
/// </summary>
public sealed record InboxNotificationDto(
    Guid Id, string Title, string Body, string? Category, string? Url, DateTime CreatedAtUtc, DateTime? ReadAtUtc);

public sealed class GetInboxQueryHandler(IUnitOfWork unitOfWork, TimeProvider time) : IRequestHandler<GetInboxQuery, GetInboxResult>
{
    public async Task<GetInboxResult> Handle(GetInboxQuery request, CancellationToken cancellationToken)
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = request.PageSize < 1 ? GetInboxQuery.DefaultPageSize : Math.Min(request.PageSize, GetInboxQuery.MaxPageSize);

        var inbox = unitOfWork.Inbox(request.UserId, time.GetUtcNow().UtcDateTime);
        var listed = inbox.OncePerNotification();

        var total = await listed.CountAsync(cancellationToken);
        var items = await listed
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new { x.Id, x.Title, x.Body, x.Category, x.Data, x.CreatedAtUtc, x.ReadAtUtc })
            .ToListAsync(cancellationToken);

        return new GetInboxResult(
            [.. items.Select(x => new InboxNotificationDto(x.Id, x.Title, x.Body, x.Category, UrlOf(x.Data), x.CreatedAtUtc, x.ReadAtUtc))],
            total, page, pageSize);
    }

    /// <summary>The link in a push's data. The data of a push queued by hand can be anything.</summary>
    private static string? UrlOf(string? data)
    {
        if (string.IsNullOrWhiteSpace(data)) return null;
        try
        {
            using var json = JsonDocument.Parse(data);
            return json.RootElement.ValueKind == JsonValueKind.Object
                   && json.RootElement.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String
                ? url.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
