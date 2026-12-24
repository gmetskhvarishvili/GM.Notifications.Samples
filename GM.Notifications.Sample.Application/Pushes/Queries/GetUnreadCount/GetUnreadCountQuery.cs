using GM.Mediator.Contracts;
using GM.Notifications.Sample.Domain.SeedWork;
using Microsoft.EntityFrameworkCore;

namespace GM.Notifications.Sample.Application.Pushes.Queries.GetUnreadCount;

/// <summary>How many of the user's push notifications are unread, each counted once however many devices it went to.</summary>
public sealed record GetUnreadCountQuery(Guid UserId) : IRequest<UnreadCountDto>;

public sealed record UnreadCountDto(int Count);

public sealed class GetUnreadCountQueryHandler(IUnitOfWork unitOfWork, TimeProvider time)
    : IRequestHandler<GetUnreadCountQuery, UnreadCountDto>
{
    public async Task<UnreadCountDto> Handle(GetUnreadCountQuery request, CancellationToken cancellationToken)
    {
        var inbox = unitOfWork.Inbox(request.UserId, time.GetUtcNow().UtcDateTime);
        return new UnreadCountDto(await inbox.OncePerNotification().CountAsync(x => x.ReadAtUtc == null, cancellationToken));
    }
}
