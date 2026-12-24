using System.Linq.Expressions;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Domain.SeedWork;
using PushNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate.PushNotification;

namespace GM.Notifications.Sample.Application.Pushes;

/// <summary>
/// The push notifications a user sees in the app. A failed delivery still counts: the user can read it here. A push
/// is stored once per device; those copies share a correlation id and template key.
/// </summary>
internal static class UserInbox
{
    public static IQueryable<PushNotification> Inbox(this IUnitOfWork unitOfWork, Guid userId, DateTime nowUtc) =>
        unitOfWork.PushNotificationRepository.Query(true).Where(IsVisibleTo(userId, nowUtc));

    /// <summary>Of the copies sent to several devices, only the one with the lowest id.</summary>
    public static IQueryable<PushNotification> OncePerNotification(this IQueryable<PushNotification> inbox) =>
        inbox.Where(x => x.CorrelationId == null || !inbox.Any(copy =>
            copy.CorrelationId == x.CorrelationId && copy.TemplateKey == x.TemplateKey && copy.Id.CompareTo(x.Id) < 0));

    private static Expression<Func<PushNotification, bool>> IsVisibleTo(Guid userId, DateTime nowUtc) =>
        x => x.UserId == userId
             && x.Status != NotificationStatus.Cancelled
             && (x.ScheduledAtUtc == null || x.ScheduledAtUtc <= nowUtc);
}
