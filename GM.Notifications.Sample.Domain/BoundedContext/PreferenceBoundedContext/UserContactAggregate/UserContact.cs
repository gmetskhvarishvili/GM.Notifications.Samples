using GM.EntityFramework.Domain.Abstractions;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;

namespace GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate;

public sealed class UserContact : GM.Notifications.Domain.Preferences.UserContact, IAggregateRoot
{
    private UserContact()
    {
    }

    private UserContact(Guid userId, DateTime nowUtc)
        : base(userId, nowUtc)
    {
    }

    public static UserContact Create(Guid userId, DateTime nowUtc) =>
        new(userId, nowUtc);
}
