using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Onboarding;

/// <summary>
/// Staff decided about someone's application to become a specialist. RecipientUserId is the applicant; the envelope's
/// UserId is who decided. Status is "approved" or "rejected".
/// </summary>
[MessageIdentity("specialist-application.decided")]
public sealed record SpecialistApplicationDecidedIntegrationEvent(
    Guid ApplicationId,
    Guid RecipientUserId,
    string Status) : IntegrationEvent;
