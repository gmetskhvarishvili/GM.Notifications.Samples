namespace GM.Notifications.Sample.API.WhatsAppMessages;

/// <summary>A WhatsApp message: a pre-approved template, its language and its ordered body parameters.</summary>
public sealed record SendWhatsAppRequest(
    string PhoneNumber,
    string TemplateName,
    string LanguageCode,
    IReadOnlyList<string> Parameters,
    DateTime? ScheduledAtUtc = null,
    string? CorrelationId = null);
