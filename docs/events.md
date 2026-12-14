# Integration event catalog

The events the Notifications service consumes. It publishes none: the Identity and OTP services publish
these through their **outbox**, and Notifications takes them in through an **inbox** and turns each one
into a notification (email, SMS or WhatsApp) that a channel worker then delivers. This is the only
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

All three are bound on the `gm.events` topic exchange by `ConsumerTopology` in
`GM.Notifications.Sample.Consumer.Worker/appsettings.json`. Messages the consumer still fails after
Wolverine's retries go to the dead-letter queue `gm.notifications.dead-letter`.

| Event (`MessageIdentity`) | Routing key | Queue | Published by | `[SensitiveData]` fields | Consumer handler (ingests) | Inbox handler (sends) |
|---|---|---|---|---|---|---|
| `UserRegisteredIntegrationEvent` (`user.registered`) | `user.registered` | `gm.notifications.user-registered` | Identity — `CreateUser` | `Email`, `Username`, `PhoneNumber` | `UserRegisteredHandler` | `UserRegisteredInboxHandler` → `SendEmailCommand` (welcome email) |
| `UserConfirmedIntegrationEvent` (`user.confirmed`) | `user.confirmed` | `gm.notifications.user-confirmed` | Identity — `ConfirmUser` | `Subject` | `UserConfirmedHandler` | `UserConfirmedInboxHandler` → by `ConfirmationType`: `0` `SendEmailCommand`, `1` `SendSmsCommand`, `2` `SendWhatsAppCommand` |
| `OtpGeneratedIntegrationEvent` (`otp.generated`) | `otp.generated` | `gm.notifications.otp-generated` | OTP — `GenerateOtp` | `Destination`, `Message` | `OtpGeneratedHandler` | `OtpGeneratedInboxHandler` → by `Channel`: `0` `SendEmailCommand`, `1` `SendSmsCommand`, `2` `SendWhatsAppCommand` |

The consumer handlers are in `GM.Notifications.Sample.Consumer.Worker/Handlers`; the inbox handlers in
`GM.Notifications.Sample.Worker/InboxHandlers/NotificationInboxHandlers.cs`, registered with
`AddGMInboxHandler<TEvent, THandler>()` in the Worker's `Program.cs`.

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
  Worker (GM.Messaging inbox worker) ── IInboxHandler<TEvent> ──▶ Send{Channel}Command
    → Pending notification row (same transaction as marking the inbox row handled)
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
- **Ordering.** Not guaranteed across events; the handlers don't depend on order.

## Operating it

The API maps GM.Messaging's admin endpoints under `/admin/messaging`: the inbox backlog, dead-lettered
rows, requeue and purge, plus subject-key re-wrap and erasure (`DELETE /admin/messaging/subject-keys/{subject}`).
They're mapped with `AllowAnonymous` here; a real service passes its own authorization policy.

## Adding an event

1. Copy the publisher's contract into `GM.Notifications.Sample.Application/Events/` as a `sealed record X : IntegrationEvent`,
   with the publisher's `[MessageIdentity("...")]` and its `[SensitiveData]` properties.
2. Bind its routing key to a new `gm.notifications.<event>` queue in the Consumer.Worker's `ConsumerTopology`.
3. Add a consumer handler that only calls `inbox.IngestAsync(message, ...)`.
4. Add an `IInboxHandler<X>` in the Worker that sends the matching command, and register it with
   `AddGMInboxHandler<X, XInboxHandler>()`. Keep it idempotent.
5. Add the row to the catalog above.
