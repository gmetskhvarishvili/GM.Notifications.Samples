using GM.Mediator.Contracts;
using GM.Notifications.Domain.Entities;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Domain.SeedWork;
using Microsoft.EntityFrameworkCore;

namespace GM.Notifications.Sample.Application.Notifications.Queries.GetSentMessages;

/// <summary>
/// The emails or SMS that were sent or tried, newest first, for staff who look into a message that didn't arrive. Never their
/// text: it holds sign-in and password codes.
/// </summary>
/// <param name="Channel">Email or Sms.</param>
/// <param name="Recipient">Part of the address or number, in any case.</param>
/// <param name="CreatedFrom">Only messages from this time on (UTC).</param>
/// <param name="CreatedTo">Only messages before this time (UTC).</param>
public sealed record GetSentMessagesQuery(
    NotificationChannel Channel,
    string? Recipient = null,
    Guid? UserId = null,
    NotificationStatus? Status = null,
    DateTime? CreatedFrom = null,
    DateTime? CreatedTo = null,
    int Page = 1,
    int PageSize = GetSentMessagesQuery.DefaultPageSize) : IRequest<GetSentMessagesResult>
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

public sealed record GetSentMessagesResult(IReadOnlyList<SentMessageDto> Items, int TotalCount, int Page, int PageSize);

/// <summary>
/// A message without its text. <c>Kind</c> says what it was about, for example <c>otp_code</c>; null when it wasn't made from a
/// template. <c>Subject</c> is null for an SMS.
/// </summary>
public sealed record SentMessageDto(
    Guid Id, string Recipient, string? Subject, string? Kind, Guid? UserId, NotificationStatus Status, int RetryCount,
    DateTime CreatedAtUtc, DateTime? SentAtUtc, DateTime? FailedAtUtc, string? FailureReason);

public sealed class GetSentMessagesQueryHandler(IUnitOfWork unitOfWork) : IRequestHandler<GetSentMessagesQuery, GetSentMessagesResult>
{
    public async Task<GetSentMessagesResult> Handle(GetSentMessagesQuery request, CancellationToken cancellationToken)
    {
        var recipient = string.IsNullOrWhiteSpace(request.Recipient) ? null : request.Recipient.Trim();
        switch (request.Channel)
        {
            case NotificationChannel.Email:
                var emails = Filter(unitOfWork.EmailNotificationRepository.Query(true), request);
                if (recipient is not null)
#pragma warning disable CA1304, CA1311, CA1862 // translated to SQL
                    emails = emails.Where(x => x.To.ToLower().Contains(recipient.ToLower()));
#pragma warning restore CA1304, CA1311, CA1862
                return await PageAsync(emails, request, page => page.Select(x => new SentMessageDto(
                    x.Id, x.To, x.Subject, x.TemplateKey, x.UserId, x.Status, x.RetryCount, x.CreatedAtUtc, x.SentAtUtc, x.FailedAtUtc,
                    x.FailureReason)), cancellationToken);
            case NotificationChannel.Sms:
                var smses = Filter(unitOfWork.SmsNotificationRepository.Query(true), request);
                if (recipient is not null)
                    smses = smses.Where(x => x.PhoneNumber.Contains(recipient));
                return await PageAsync(smses, request, page => page.Select(x => new SentMessageDto(
                    x.Id, x.PhoneNumber, null, x.TemplateKey, x.UserId, x.Status, x.RetryCount, x.CreatedAtUtc, x.SentAtUtc, x.FailedAtUtc,
                    x.FailureReason)), cancellationToken);
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Channel, "Only emails and SMS.");
        }
    }

    private static IQueryable<T> Filter<T>(IQueryable<T> messages, GetSentMessagesQuery request) where T : NotificationBase
    {
        if (request.UserId is { } userId) messages = messages.Where(x => x.UserId == userId);
        if (request.Status is { } status) messages = messages.Where(x => x.Status == status);
        if (request.CreatedFrom is { } from)
        {
            var start = Utc(from);
            messages = messages.Where(x => x.CreatedAtUtc >= start);
        }

        if (request.CreatedTo is { } to)
        {
            var end = Utc(to);
            messages = messages.Where(x => x.CreatedAtUtc < end);
        }

        return messages;
    }

    private static async Task<GetSentMessagesResult> PageAsync<T>(
        IQueryable<T> messages, GetSentMessagesQuery request, Func<IQueryable<T>, IQueryable<SentMessageDto>> select,
        CancellationToken cancellationToken) where T : NotificationBase
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = request.PageSize < 1
            ? GetSentMessagesQuery.DefaultPageSize
            : Math.Min(request.PageSize, GetSentMessagesQuery.MaxPageSize);
        var total = await messages.CountAsync(cancellationToken);
        var ordered = messages.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize);
        return new GetSentMessagesResult(await select(ordered).ToListAsync(cancellationToken), total, page, pageSize);
    }

    private static DateTime Utc(DateTime time) =>
        time.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : time.ToUniversalTime();
}
