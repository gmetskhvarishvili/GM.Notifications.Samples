# Integration event catalog

The events the Notifications service consumes. It publishes none: the Identity and OTP services publish
these through their **outbox**, and Notifications takes them in through an **inbox**, keeps its own copy of
what it needs about each user (contact details, language), and sends notifications that the channel workers deliver. This is the only
coupling between the services. The publishers' side is in the Identity sample's `docs/events.md`.

## Envelope

Every event is a `sealed record … : IntegrationEvent` (GM.Messaging), in
`GM.Notifications.Sample.Application/Events/`. The base envelope carries the fields all consumers rely on:

| Field | Purpose |
|---|---|
| `EventId` | Unique id — the **idempotency key** the inbox dedups on. |
| `OccurredOn` | When the event was raised. |
| actor / correlation metadata | `UserId`, `CorrelationId`, and tenant context, stamped by the publisher. The inbox handlers pass `UserId` on to the notification they create. |

Notifications keeps its **own copy** of each contract, in its own namespace. `[MessageIdentity("...")]` is
the cross-service wire name: it must match the alias on the publisher, so Wolverine resolves the local type
from the incoming message-type header. Never change it when moving or renaming the type.

## Catalog

All but the order event are bound on the `gm.events` topic exchange by `ConsumerTopology` in
`GM.Notifications.Sample.Consumer.Worker/appsettings.json`. Messages the consumer still fails after
Wolverine's retries go to the dead-letter queue `gm.notifications.dead-letter`.

Every message to a user goes through `DispatchNotificationCommand` (GM.Notifications.Dispatching). The
account messages below are the **mandatory** `account` category: they ignore preferences and go to the
channel and address the event names.

| Event (`MessageIdentity`) | Queue | Published by | `[SensitiveData]` fields | Inbox handler does |
|---|---|---|---|---|
| `UserRegisteredIntegrationEvent` (`user.registered`) | `gm.notifications.user-registered` | Identity: `CreateUser` | `Email`, `Username`, `PhoneNumber` | Stores the contact (unverified); turns promotions on for push and email when `Consents` holds `Preferences:MarketingConsentType`; sends the `welcome` email to the event's email. |
| `UserConfirmedIntegrationEvent` (`user.confirmed`) | `gm.notifications.user-confirmed` | Identity: `ConfirmUser` | `Subject` | Marks the email (`ConfirmationType` 0) or phone (1 SMS, 2 WhatsApp) verified and acknowledges it on that channel (`contact_confirmed`). A WhatsApp confirmation is **not** a WhatsApp opt-in. |
| `OtpGeneratedIntegrationEvent` (`otp.generated`) | `gm.notifications.otp-generated` | OTP: `GenerateOtp` | `Destination`, `Message` | Sends the code (`otp_code`) by `Channel`: `0` email, `1` SMS, `2` WhatsApp (as Identity numbers them). |
| `SecurityAlertRaisedIntegrationEvent` (`user.security.alert`) | `gm.notifications.security-alert` | Identity | `Subject` | Emails a `security_alert` (to `Subject` when it is an email, else to the email on file). |
| `UserDeletedIntegrationEvent` (`user.deleted`) | `gm.notifications.user-deleted` | Identity | (none: `UserId` is in the envelope) | Hard-deletes the user's preferences, contact, devices, skip records and notification rows. |
| `UserContactChangedIntegrationEvent` (`user.contact-changed`) | `gm.notifications.user-contact-changed` | **Not published yet** | `Email`, `Phone` | Updates email and phone with their verification state; a change older than the stored one is ignored. |
| `UserLanguageChangedIntegrationEvent` (`user.language.changed`) | `gm.notifications.user-language-changed` | Identity: `PATCH /me/preferences`, only when the language actually changes | (none) | Sets the language (`ka`, `ru`, `en`; anything else is ignored). |
| `SessionRevokedIntegrationEvent` (`user.session-revoked`) | `gm.notifications.session-revoked` | **Not published yet** | (none) | Deletes the device with that `DeviceId`, so it gets no more pushes. Identity's sessions don't record a device id today, so Identity needs that first. |
| `OrderStatusChangedIntegrationEvent` (`order.status-changed`) | `gm.notifications.order-status-changed`, on the fanout exchange `helpio.orders.notifications` | Helpio Orders: paying for an order, each step of the specialist, approving or reporting the finished work, proposing, answering or taking back a change of the job, and cancelling a paid order | (none) | Tells `RecipientUserId` in the `order_updates` category, with the template for `RecipientRole` and `Status` (`NotificationTemplateKeys.ForOrder`): a push, and always an entry in the list in the app (`AlwaysInInbox`), even with pushes off or no phone. These have no email texts, so no email goes out. |
| `SupportTicketUpdatedIntegrationEvent` (`support.ticket-updated`) | `gm.notifications.support-ticket-updated`, on the fanout exchange `helpio.support.notifications` | Helpio Support: staff answering or closing a ticket whose requester isn't looking at it | (none) | Tells `RecipientUserId` in the `support` category, with the template for `Status` (`NotificationTemplateKeys.ForSupport`): a push, and always an entry in the list in the app. No email texts, so no email goes out. |
| `SpecialistApplicationDecidedIntegrationEvent` (`specialist-application.decided`) | `gm.notifications.specialist-application-decided`, on the fanout exchange `helpio.onboarding.notifications` | Helpio Onboarding: staff approving or rejecting an application to become a specialist | (none) | Tells `RecipientUserId` in the `support` category, with the template for `Status` (`NotificationTemplateKeys.ForSpecialistApplication`): a push, and always an entry in the list in the app. No email texts, so no email goes out. |

Not consumed: `user.password.reset.requested`. The reset code should reach the user through OTP's
`otp.generated` like every other code; having OTP issue it is a follow-up on the OTP and Identity side.

The consumer handlers are in `GM.Notifications.Sample.Consumer.Worker/Handlers`; the inbox handlers in
`GM.Notifications.Sample.Worker/InboxHandlers/NotificationInboxHandlers.cs`, registered with
`AddGMInboxHandler<TEvent, THandler>()` in the Worker's `Program.cs`.

### Business events (planned)

Notifications for the toggleable categories come from business events that nothing publishes yet. When
they exist, each gets an inbox handler that sends `DispatchNotificationCommand` with its category:

| Event | Category | Template |
|---|---|---|
| `reminder.due` | `reminders` | `appointment_reminder` |
| `campaign.published` | `promotions` | `promotion` |

Until then, `POST /api/v1/notifications/notify` (Development only) runs the same dispatch by hand.

## Personal data

The `[SensitiveData]` fields above are encrypted (AES-256-GCM) on RabbitMQ, in the inbox rows and in dead
letters; ids, types and routing stay readable. The handlers get the plain values. Every host that reads
them needs:

- the same key ring as the publishers, `Messaging:SensitiveData` (a sample key in appsettings; use a
  secret store in production), and
- the same subject-key database, `ConnectionStrings:SubjectKeys`. Values of an event whose subject is a
  person are encrypted with that person's own key; forgetting the person deletes the key, and their data
  in every message and row becomes unreadable (crypto-shredding). The sample points it at the Identity
  sample's `GMIdentitySampleSubjectKeys` database. GM.Messaging creates the database and the
  `subject_keys` table at startup.

`AddGMInbox<InboxMessage, ApplicationDbContext>(configuration)` (in `AddPersistence`) sets both up from
configuration. See "Personal data in events" in the GM.Messaging README.

## Flow

```
Identity / OTP outbox ──(gm.events, routing key)──▶ gm.notifications.<event> queue
  Consumer.Worker handler ── IngestAsync ──▶ inbox_messages row (encrypted)
  Worker (GM.Messaging inbox worker) ── IInboxHandler<TEvent> ──▶ contact commands / DispatchNotificationCommand
    → contact rows, Pending notification rows and skip records (same transaction as marking the inbox row handled)
  {Channel}Worker ── delivers ──▶ MarkSent / MarkFailed (retry)
```

## Delivery semantics

- **At-least-once.** The publishers' outbox publishes each event at least once; Wolverine retries
  transient consumer failures (`Messaging:Retry`, `Messaging:CircuitBreaker`).
- **Idempotent intake.** The inbox records each `EventId` per consumer and skips duplicates, so
  re-delivery is safe.
- **Handled once, in one transaction.** The inbox worker runs each handler in the same transaction as
  marking its row handled, so the notification the send command saves commits with it. A failure rolls
  back and is retried with backoff, then dead-lettered (`Messaging:Inbox`).
- **Idempotent handlers.** A replayed event changes nothing: contact commands upsert, deletes tolerate
  missing rows, and `DispatchNotificationCommand` does nothing when a message with the same correlation
  id (the event id) and template was already dispatched.
- **Ordering.** Not guaranteed across events. Contact changes carry their time, and an older one never
  overwrites a newer one; registration only fills in details that are not stored yet.

## Operating it

The API maps GM.Messaging's admin endpoints under `/admin/messaging`: the inbox backlog, dead-lettered
rows, requeue and purge, plus subject-key re-wrap and erasure (`DELETE /admin/messaging/subject-keys/{subject}`).
They're mapped with `AllowAnonymous` here; a real service passes its own authorization policy.

## Adding an event

1. Copy the publisher's contract into `GM.Notifications.Sample.Application/Events/` as a `sealed record X : IntegrationEvent`,
   with the publisher's `[MessageIdentity("...")]` and its `[SensitiveData]` properties.
2. Bind its routing key to a new `gm.notifications.<event>` queue in the Consumer.Worker's `ConsumerTopology`.
3. Add a consumer handler that only calls `inbox.IngestAsync(message, ...)`.
4. Add an `IInboxHandler<X>` in the Worker that sends `DispatchNotificationCommand` (or a contact command), and register it with
   `AddGMInboxHandler<X, XInboxHandler>()`. Keep it idempotent.
5. Add the row to the catalog above.
