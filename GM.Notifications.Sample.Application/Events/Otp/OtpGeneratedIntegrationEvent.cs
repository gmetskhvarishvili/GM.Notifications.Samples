using GM.Messaging.Domain.Events;
using Wolverine.Attributes;

namespace GM.Notifications.Sample.Application.Events.Otp;

/// <summary>
/// GM.Notifications' copy of GM.OTP's OtpGenerated contract: a rendered one-time-code message to
/// deliver. Channel is the one the code was requested on (0 = Email, 1 = SMS, 2 = WhatsApp).
/// MessageIdentity must match the alias on the publisher (GM.OTP) so Wolverine resolves this local
/// type from the incoming cross-service message-type header.
/// </summary>
[MessageIdentity("otp.generated")]
public sealed record OtpGeneratedIntegrationEvent(
    [property: SensitiveData] string Destination,
    int Channel,
    string Purpose,
    [property: SensitiveData] string Message) : IntegrationEvent;
