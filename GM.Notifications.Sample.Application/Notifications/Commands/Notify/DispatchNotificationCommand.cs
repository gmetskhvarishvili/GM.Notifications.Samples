using GM.Mediator.Contracts;
using GM.Notifications.Dispatching.Abstractions;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Sample.Domain.SeedWork;

namespace GM.Notifications.Sample.Application.Notifications.Commands.Notify;

/// <summary>
/// Sends a notification to a user through <see cref="INotificationDispatcher"/> and commits what it queued and
/// skipped. Every notification the service sends to a user goes through this command.
/// </summary>
/// <remarks>
/// Idempotent per correlation id: a request whose correlation id (an event id, for event-driven messages) and
/// template were already dispatched does nothing, so a replayed event never sends the same message twice.
/// </remarks>
public sealed record DispatchNotificationCommand(NotificationRequest Request) : IRequest<DispatchResult>;

public sealed class DispatchNotificationCommandHandler(INotificationDispatcher dispatcher, IUnitOfWork unitOfWork)
    : IRequestHandler<DispatchNotificationCommand, DispatchResult>
{
    public async Task<DispatchResult> Handle(DispatchNotificationCommand request, CancellationToken cancellationToken)
    {
        if (request.Request.CorrelationId is { } correlationId
            && await AlreadyDispatchedAsync(correlationId, request.Request.TemplateKey, cancellationToken))
            return new DispatchResult([]);

        // A push is stored once per device; the correlation id is what tells the copies are one notification.
        var notification = request.Request.CorrelationId is null
            ? request.Request with { CorrelationId = Guid.NewGuid().ToString() }
            : request.Request;
        var result = await dispatcher.NotifyAsync(notification, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }

    private async Task<bool> AlreadyDispatchedAsync(string correlationId, string templateKey, CancellationToken ct) =>
        await unitOfWork.EmailNotificationRepository.ExistsAsync(x => x.CorrelationId == correlationId && x.TemplateKey == templateKey, ct)
        || await unitOfWork.SmsNotificationRepository.ExistsAsync(x => x.CorrelationId == correlationId && x.TemplateKey == templateKey, ct)
        || await unitOfWork.WhatsAppNotificationRepository.ExistsAsync(x => x.CorrelationId == correlationId && x.TemplateKey == templateKey, ct)
        || await unitOfWork.PushNotificationRepository.ExistsAsync(x => x.CorrelationId == correlationId && x.TemplateKey == templateKey, ct)
        || await unitOfWork.SkippedNotificationRepository.ExistsAsync(x => x.CorrelationId == correlationId && x.TemplateKey == templateKey, ct);
}
