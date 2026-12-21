using GM.EntityFramework.Domain.Abstractions;

namespace GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.WhatsAppNotificationAggregate;

public sealed class WhatsAppNotification : GM.Notifications.Domain.Entities.WhatsAppNotification, IAggregateRoot
{
    private WhatsAppNotification()
    {
    }

    private WhatsAppNotification(
        string phoneNumber,
        string templateName,
        string languageCode,
        IEnumerable<string> parameters,
        int maxRetries,
        DateTime? scheduledAtUtc,
        string? correlationId,
        Guid? userId)
        : base(phoneNumber, templateName, languageCode, parameters, maxRetries, scheduledAtUtc, correlationId, userId)
    {
    }

    public static WhatsAppNotification Create(
        string phoneNumber,
        string templateName,
        string languageCode,
        IEnumerable<string> parameters,
        int maxRetries,
        DateTime? scheduledAtUtc = null,
        string? correlationId = null,
        Guid? userId = null) =>
        new(phoneNumber, templateName, languageCode, parameters, maxRetries, scheduledAtUtc, correlationId, userId);
}
