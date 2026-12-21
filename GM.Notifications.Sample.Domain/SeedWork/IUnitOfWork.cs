using GM.EntityFramework.Domain.Repositories;
using GM.Notifications.Sample.Domain.BoundedContext.MessagingBoundedContext.InboxMessageAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.EmailNotificationAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.SlackMessageAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.SmsNotificationAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.WhatsAppNotificationAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.NotificationPreferenceAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.SkippedNotificationAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserDeviceAggregate.Interfaces;

namespace GM.Notifications.Sample.Domain.SeedWork;

public interface IUnitOfWork : IGenericUnitOfWork
{
    IEmailNotificationRepository EmailNotificationRepository { get; }
    ISmsNotificationRepository SmsNotificationRepository { get; }
    IWhatsAppNotificationRepository WhatsAppNotificationRepository { get; }
    IPushNotificationRepository PushNotificationRepository { get; }
    ISlackNotificationRepository SlackNotificationRepository { get; }
    IInboxMessageRepository InboxMessageRepository { get; }
    INotificationPreferenceRepository NotificationPreferenceRepository { get; }
    IUserContactRepository UserContactRepository { get; }
    IUserDeviceRepository UserDeviceRepository { get; }
    ISkippedNotificationRepository SkippedNotificationRepository { get; }
}
