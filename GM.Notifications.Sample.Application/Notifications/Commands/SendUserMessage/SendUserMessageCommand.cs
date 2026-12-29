using FluentValidation;
using GM.Mediator.Contracts;
using GM.Notifications.Dispatching.Models;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Application.Notifications.Commands.Notify;

namespace GM.Notifications.Sample.Application.Notifications.Commands.SendUserMessage;

/// <summary>
/// Staff write to one user in their own words. The user always finds it in the app's list; it is also pushed, unless they
/// turned support pushes off or have no phone that takes them.
/// </summary>
/// <param name="MessageId">Made by the sender: sending the same one again does nothing, so a retry never writes twice.</param>
public sealed record SendUserMessageCommand(Guid UserId, string Title, string Text, Guid? MessageId) : IRequest<SendUserMessageResult>;

/// <param name="IsPushed">Whether a push is on its way too. False when it is only in the app's list.</param>
/// <param name="Reason">Why there is no push, such as no_push_device; null when there is one, or they turned pushes off.</param>
public sealed record SendUserMessageResult(bool IsPushed, string? Reason);

public sealed class SendUserMessageCommandValidator : AbstractValidator<SendUserMessageCommand>
{
    public SendUserMessageCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Text).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.MessageId).NotEqual(Guid.Empty);
    }
}

public sealed class SendUserMessageCommandHandler(IMediator mediator) : IRequestHandler<SendUserMessageCommand, SendUserMessageResult>
{
    public async Task<SendUserMessageResult> Handle(SendUserMessageCommand request, CancellationToken cancellationToken)
    {
        var notification = new NotificationRequest(
            request.UserId, NotificationCategories.Support, NotificationTemplateKeys.StaffMessage)
        {
            Data = new Dictionary<string, string> { ["title"] = request.Title.Trim(), ["text"] = request.Text.Trim() },
            CorrelationId = request.MessageId?.ToString(),
        };
        var result = await mediator.Send(new DispatchNotificationCommand(notification) { AlwaysInInbox = true }, cancellationToken);

        var push = result.Channels.FirstOrDefault(c => c.Channel == NotificationChannel.Push);
        return new SendUserMessageResult(push?.Status == ChannelOutcomeStatus.Queued, push?.Reason);
    }
}
