using GM.EntityFramework.Persistence.Repositories;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.NotificationPreferenceAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.NotificationPreferenceAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.SkippedNotificationAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.SkippedNotificationAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate.Interfaces;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserDeviceAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserDeviceAggregate.Interfaces;
using GM.Notifications.Sample.Persistence.Context;

namespace GM.Notifications.Sample.Persistence.Repositories;

public sealed class NotificationPreferenceRepository(ApplicationDbContext context)
    : GenericRepository<NotificationPreference, ApplicationDbContext>(context), INotificationPreferenceRepository;

public sealed class UserContactRepository(ApplicationDbContext context)
    : GenericRepository<UserContact, ApplicationDbContext>(context), IUserContactRepository;

public sealed class UserDeviceRepository(ApplicationDbContext context)
    : GenericRepository<UserDevice, ApplicationDbContext>(context), IUserDeviceRepository;

public sealed class SkippedNotificationRepository(ApplicationDbContext context)
    : GenericRepository<SkippedNotification, ApplicationDbContext>(context), ISkippedNotificationRepository;
