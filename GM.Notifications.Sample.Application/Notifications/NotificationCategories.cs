using GM.Notifications.Dispatching;
using GM.Notifications.Domain.Enums;

namespace GM.Notifications.Sample.Application.Notifications;

/// <summary>
/// The sample's notification categories, all defined here. To add one, add a constant and one line in
/// <see cref="Register"/>; it then shows up in the preferences matrix with the defaults given there.
/// </summary>
public static class NotificationCategories
{
    public const string OrderUpdates = "order_updates";
    public const string Reminders = "reminders";
    public const string Promotions = "promotions";

    /// <summary>Answers to the user's support tickets and to their application to become a specialist, and messages staff write to them.</summary>
    public const string Support = "support";

    /// <summary>
    /// Mandatory account messages (welcome, confirmations, one-time codes, password reset, security alerts, payment
    /// receipts): they bypass preferences, go by email unless the event names a channel, and are never a toggle.
    /// </summary>
    public const string Account = "account";

    public static void Register(DispatchingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options
            .AddCategory(OrderUpdates, NotificationChannel.Push, NotificationChannel.Email)
            .AddCategory(Reminders, NotificationChannel.Push)
            .AddOptInCategory(Promotions)
            .AddCategory(Support, NotificationChannel.Push)
            .AddMandatoryCategory(Account);
    }
}

/// <summary>The template keys the sample renders (Common/Resources/NotificationTemplates*.resx).</summary>
public static class NotificationTemplateKeys
{
    public const string OrderShipped = "order_shipped";
    public const string AppointmentReminder = "appointment_reminder";
    public const string Promotion = "promotion";
    public const string Welcome = "welcome";
    public const string ContactConfirmed = "contact_confirmed";
    public const string OtpCode = "otp_code";
    public const string SecurityAlert = "security_alert";
    public const string PaymentReceipt = "payment_receipt";

    /// <summary>Staff's own words to a user, the same in every language.</summary>
    public const string StaffMessage = "staff_message";

    /// <summary>
    /// The template that tells an order's customer or specialist (RecipientRole) about its new status, both as
    /// OrderStatusChangedIntegrationEvent names them; null when there is nothing to tell.
    /// </summary>
    public static string? ForOrder(string recipientRole, string status) => (recipientRole, status) switch
    {
        ("specialist", "new") => "job_new",
        ("specialist", "cancelled") => "job_cancelled",
        ("specialist", "approved") => "job_approved",
        ("specialist", "autoApproved") => "job_auto_approved",
        ("specialist", "reported") => "job_reported",
        ("specialist", "changeAccepted") => "job_change_accepted",
        ("specialist", "changeDeclined") => "job_change_declined",
        ("specialist", "changeExpired") => "job_change_expired",
        ("specialist", "rescheduled") => "job_rescheduled",
        ("specialist", "reassigned") => "job_reassigned",
        ("specialist", "detailsChanged") => "job_details_changed",
        ("customer", "rescheduled") => "order_rescheduled",
        ("customer", "reassigned") => "order_reassigned",
        ("specialist", "reminder") => "job_reminder",
        ("customer", "reminder") => "order_reminder",
        ("customer", "accepted") => "order_accepted",
        ("customer", "declined") => "order_declined",
        ("customer", "onTheWay") => "order_on_the_way",
        ("customer", "started") => "order_started",
        ("customer", "finished") => "order_finished",
        ("customer", "cancelled") => "order_cancelled",
        ("customer", "cancelledAfterChange") => "order_cancelled_after_change",
        ("customer", "changeProposed") => "order_change_proposed",
        ("customer", "changeWithdrawn") => "order_change_withdrawn",
        _ => null,
    };

    /// <summary>The category of such a notice, which people turn on and off: reminders have their own.</summary>
    public static string CategoryOfOrder(string status) =>
        status == "reminder" ? NotificationCategories.Reminders : NotificationCategories.OrderUpdates;

    /// <summary>The template for a support ticket's new status, as SupportTicketUpdatedIntegrationEvent names it; null when unknown.</summary>
    public static string? ForSupport(string status) => status switch
    {
        "answered" => "support_answered",
        "closed" => "support_closed",
        _ => null,
    };

    /// <summary>
    /// The template for a decided application to become a specialist, as SpecialistApplicationDecidedIntegrationEvent
    /// names it; null when unknown.
    /// </summary>
    public static string? ForSpecialistApplication(string status) => status switch
    {
        "approved" => "specialist_application_approved",
        "rejected" => "specialist_application_rejected",
        _ => null,
    };
}

/// <summary>The wire names of the user-facing channels in the preferences API.</summary>
public static class ChannelNames
{
    public const string Push = "push";
    public const string Email = "email";
    public const string Sms = "sms";
    public const string WhatsApp = "whatsapp";

    public static string ToName(NotificationChannel channel) => channel switch
    {
        NotificationChannel.Push => Push,
        NotificationChannel.Email => Email,
        NotificationChannel.Sms => Sms,
        NotificationChannel.WhatsApp => WhatsApp,
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Not a user-facing channel."),
    };

    public static bool TryParse(string? name, out NotificationChannel channel)
    {
        switch (name)
        {
            case Push: channel = NotificationChannel.Push; return true;
            case Email: channel = NotificationChannel.Email; return true;
            case Sms: channel = NotificationChannel.Sms; return true;
            case WhatsApp: channel = NotificationChannel.WhatsApp; return true;
            default: channel = default; return false;
        }
    }
}
