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

/// <summary>A push notification as the user sees it. <c>ReadAtUtc</c> is null while it is unread.</summary>
public sealed record InboxNotificationDto(
    Guid Id, string Title, string Body, string? Category, DateTime CreatedAtUtc, DateTime? ReadAtUtc);

public sealed class GetInboxQueryHandler(IUnitOfWork unitOfWork, TimeProvider time) : IRequestHandler<GetInboxQuery, GetInboxResult>
{
    public async Task<GetInboxResult> Handle(GetInboxQuery request, CancellationToken cancellationToken)
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = request.PageSize < 1 ? GetInboxQuery.DefaultPageSize : Math.Min(request.PageSize, GetInboxQuery.MaxPageSize);

        var inbox = unitOfWork.Inbox(request.UserId, time.GetUtcNow().UtcDateTime);
        // Of the copies sent to several devices, only the one with the lowest id is listed.
        var listed = inbox.Where(x => x.CorrelationId == null || !inbox.Any(copy =>
            copy.CorrelationId == x.CorrelationId && copy.TemplateKey == x.TemplateKey && copy.Id.CompareTo(x.Id) < 0));

        var total = await listed.CountAsync(cancellationToken);
        var items = await listed
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new InboxNotificationDto(x.Id, x.Title, x.Body, x.Category, x.CreatedAtUtc, x.ReadAtUtc))
            .ToListAsync(cancellationToken);

        return new GetInboxResult(items, total, page, pageSize);
    }
}
