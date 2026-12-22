using GM.Mediator.Contracts;
using GM.Notifications.Sample.Domain.SeedWork;
using Microsoft.EntityFrameworkCore;
using PushNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate.PushNotification;

namespace GM.Notifications.Sample.Application.Pushes.Commands.MarkPushesRead;

/// <summary>
/// Marks one of the user's push notifications read, on every device it was sent to. Returns false when the user has no
/// such notification. Repeating it keeps the first read time.
/// </summary>
public sealed record MarkPushReadCommand(Guid UserId, Guid Id) : IRequest<bool>;

/// <summary>Marks all of the user's push notifications read.</summary>
public sealed record MarkAllPushesReadCommand(Guid UserId) : IRequest;

public sealed class MarkPushesReadCommandHandlers(IUnitOfWork unitOfWork, TimeProvider time) :
    IRequestHandler<MarkPushReadCommand, bool>,
    IRequestHandler<MarkAllPushesReadCommand>
{
    public async Task<bool> Handle(MarkPushReadCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var inbox = unitOfWork.Inbox(request.UserId, now);
        var push = await inbox.Where(x => x.Id == request.Id)
            .Select(x => new { x.CorrelationId, x.TemplateKey })
            .FirstOrDefaultAsync(cancellationToken);
        if (push is null) return false;

        await MarkReadAsync(
            inbox.Where(x => x.Id == request.Id
                             || (push.CorrelationId != null && x.CorrelationId == push.CorrelationId && x.TemplateKey == push.TemplateKey)),
            now, cancellationToken);
        return true;
    }

    public async Task Handle(MarkAllPushesReadCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await MarkReadAsync(unitOfWork.Inbox(request.UserId, now), now, cancellationToken);
    }

    // One UPDATE of this column only, so it can't undo what the push worker writes to the same rows.
    private static Task<int> MarkReadAsync(IQueryable<PushNotification> pushes, DateTime nowUtc, CancellationToken cancellationToken) =>
        pushes.Where(x => x.ReadAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.ReadAtUtc, nowUtc), cancellationToken);
}
