<p align="center">
  <img src="icon.png" alt="GM.Notifications Samples" width="140" height="140" />
</p>

# GM.Notifications Samples

[![CI](https://github.com/gmetskhvarishvili/GM.Notifications.Samples/actions/workflows/ci.yml/badge.svg)](https://github.com/gmetskhvarishvili/GM.Notifications.Samples/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A layered **DDD + CQRS** sample that shows how to build a real multi-channel notification system on
the **GM.\*** ecosystem: **[GM.Notifications](https://www.nuget.org/packages/GM.Notifications)**
(Email / SMS / WhatsApp / Push / Slack channels + the persisted, retrying notification model),
**[GM.API](https://www.nuget.org/packages/GM.API)** (Web API startup, versioning, Swagger),
**[GM.Mediator](https://www.nuget.org/packages/GM.Mediator)** (CQRS dispatch),
**[GM.EntityFramework](https://www.nuget.org/packages/GM.EntityFramework)** (repository / unit of
work / auditing), **[GM.Messaging](https://www.nuget.org/packages/GM.Messaging)** (Wolverine +
RabbitMQ inbox) and **[GM.Exceptions](https://www.nuget.org/packages/GM.Exceptions)**. Targets
**.NET 10**, backed by **PostgreSQL**.

## What it demonstrates

- An **API** (`GM.Notifications.Sample.API`) that accepts notification requests per channel
  (send / send-batch / cancel commands and list / by-id queries) and **persists** them as
  `Pending` notifications — it does not send inline.
- **Per-channel worker services** (`EmailWorker`, `SmsWorker`, `WhatsAppWorker`, `PushWorker`,
  `SlackWorker`) that poll for due notifications, deliver them through the matching
  `GM.Notifications.<Channel>` sender, and drive the `NotificationBase` lifecycle
  (`IsReadyToSend` → `MarkSent` / `MarkFailed` with retry).
- A **Consumer.Worker** that subscribes to integration events over **RabbitMQ** (e.g.
  `user.registered`, `user.confirmed`, `otp.generated`) and turns them into notifications via an
  inbox — showing how notifications get created from other services' events. The inbox is
  registered with `AddGMInbox<InboxMessage, ApplicationDbContext>(configuration)`, using GM.Messaging's
  built-in EF Core store. That one call also attaches GM.Messaging's save interceptors to
  `ApplicationDbContext` and sets up the `[SensitiveData]` key ring from configuration, so the DbContext
  registrations carry only the app's own provider settings. The `inbox_messages` table lives in the
  shared `messaging` schema; the `UpgradeGMMessagingTo2` and `UpgradeGMMessagingTo3` migrations add the
  GM.Messaging 2.0 and 3.0 columns (4.0 needs no database change, but declares its queues' exchanges
  with the alternate exchange `gm.unrouted`: on a broker that already has them, delete those exchanges
  once and the consumer recreates them; 4.x to 5.0 needs no database change either; the
  `InboxOrderingKey` migration adds GM.Messaging 6.0's `ordering_key` column and its index). Personal data in
  the incoming events (emails, phone numbers, usernames, OTP destinations and codes) is
  `[SensitiveData]`: ciphertext in the inbox and on RabbitMQ, decrypted for the handlers with the key
  ring in `Messaging:SensitiveData`, shared with the Identity and OTP samples. Every host that calls
  `AddGMInbox(configuration)` also has `ConnectionStrings:SubjectKeys`, pointing at the **same**
  subject-key database as the Identity sample (`GMIdentitySampleSubjectKeys`): values of an event about
  a person are encrypted with that person's own key, so every service that reads them must reach the
  same `subject_keys` table, and forgetting the person makes their data unreadable everywhere. GM.Messaging
  creates the database and table at startup. The event contracts live in
  `GM.Notifications.Sample.Application/Events` (see [docs/events.md](docs/events.md)). The consumer's handlers
  only ingest: they store events with `IngestAsync` and touch nothing else in the database, so they
  need no unit of work; the background worker runs GM.Messaging's inbox worker (`AddGMInboxWorker`)
  with one `IInboxHandler<TEvent>` per event (`Worker/InboxHandlers`), which sends the matching
  email, SMS or WhatsApp command. Failures retry with backoff and are dead-lettered after the last
  attempt (`Messaging:Inbox` settings).
- **Operations endpoints** on the API: GM.Messaging's admin endpoints (`app.MapGMMessagingAdmin(...)`,
  GM.Messaging.AspNetCore) under `/admin/messaging` — the inbox backlog, dead-lettered rows, requeue
  and purge, plus subject-key re-wrap and erasure. They're mapped with `AllowAnonymous`: the sample
  leaves authorization to the service, which passes its own policy (`admin.AuthorizationPolicy`).
  `/health/ready` checks the database (`AddGMDatabaseCheck<ApplicationDbContext>()` in
  `AddInfrastructure`, GM.HealthChecks.EntityFramework); `/health/live` runs no checks.
- **CQRS** with GM.Mediator; **DDD** aggregates per channel (deriving from
  `GM.Notifications.Domain`'s `NotificationBase`); localized errors via GM.Exceptions.

## Notification preferences

Users choose, per **category** and **channel**, what they get. The dispatcher (GM.Notifications.Dispatching)
decides for every message which channels it goes out on; the channel workers then deliver it as before.

| Category | Push | Email | SMS | WhatsApp | Notes |
|---|---|---|---|---|---|
| `order_updates` | on | on | off | off | |
| `reminders` | on | off | off | off | |
| `promotions` | off | off | off | off | Opt-in only. Marketing consent at sign-up turns push and email on. |
| `support` | on | off | off | off | Answers to support tickets, and to applications to become a specialist. |
| `account` | | | | | **Mandatory**, not in the matrix: welcome, confirmations, one-time codes, security alerts, payment receipts. Sent to the channel and address the event names, else by email. |

The defaults apply until a user changes a cell; only changed cells are stored. Categories are defined in
one place, `Application/Notifications/NotificationCategories.cs`.

A channel is used only when the user turned it on **and** can receive it: push needs a device with a
token and OS permission granted; email and SMS need a verified address; WhatsApp needs a verified phone
**and** an explicit opt-in (turning WhatsApp on in preferences records it, with its time). A channel that
is on but cannot be used is recorded in `preferences.SkippedNotifications` with the reason
(`no_push_device`, `email_not_verified`, `phone_missing`, `whatsapp_not_opted_in`, `template_missing`, …).

Content comes from templates in the user's language (`ka`, the default, `ru`, `en`):
`Common/Resources/NotificationTemplates{Ka,Ru,En}.resx`, keyed `{template}.{Channel}.{Part}`, with
`{name}` placeholders. A missing translation falls back to Georgian. WhatsApp sends pre-approved templates:
`WhatsAppTemplates:{template}` maps each to its name and parameter order. Push messages carry
`data: { category, url }`, the url a deep link under `Notifications:DeepLinkBaseUrl`.

This service keeps its own copy of what it needs about a user (email, phone, verification, language),
fed by Identity's events (see [docs/events.md](docs/events.md)); it never calls Identity to send.

### Endpoints

All take the user from the access token (`[Authorize]`), never from the body or the `X-GM-User-Id`
header. The token is checked with Identity's introspection endpoint (`IdentityApi:BaseUrl`, `ClientId`,
`ClientSecret`).

| Method | Path | |
|---|---|---|
| `GET` | `/api/v1/notifications/preferences` | The full matrix (`isDefault` marks untouched cells) and each channel's eligibility. |
| `PUT` | `/api/v1/notifications/preferences` | Change some cells: `{ "preferences": [ { "category", "channel", "enabled" } ] }`. Returns the matrix. |
| `PUT` | `/api/v1/notifications/devices` | Register or refresh this install: `{ "deviceId", "platform", "pushToken", "osPermission", "appVersion" }`. |
| `DELETE` | `/api/v1/notifications/devices/{deviceId}` | Logout on this install. Always 204. |
| `GET` | `/api/v1/notifications/inbox?currentPage&pageSize` | The user's push notifications, newest first, each once however many devices it went to. Paging is in `X-Pagination`; `readAtUtc` is null while unread. |
| `GET` | `/api/v1/notifications/inbox/unread-count` | `{ count }`: how many are unread. |
| `PUT` | `/api/v1/notifications/inbox/{id}/read` | Mark one read. 404 when it isn't the user's. |
| `PUT` | `/api/v1/notifications/inbox/read` | Mark all read. |
| `POST` | `/api/v1/notifications/notify` | **Development only.** Run a notification through the dispatcher: `{ "userId", "category", "templateKey", "data" }`. |

`GM.Notifications.Sample.API.http` has ready-made requests. A push token is unique: registering it on
another install moves it there. When Firebase says a token is no longer registered, the PushWorker deletes the device.

### Configuration

| Key | Where | Secret |
|---|---|---|
| `IdentityApi:BaseUrl`, `IdentityApi:ClientId` | API | no |
| `IdentityApi:ClientSecret` | API | **yes**: user secrets or `IdentityApi__ClientSecret`; empty in appsettings, and without it every token is rejected |
| `Notifications:DeepLinkBaseUrl` | API, Worker | no |
| `Preferences:MarketingConsentType` | Worker | no: the consent type in `user.registered` that means marketing |
| `WhatsAppTemplates:{template}:Name` / `:Parameters` | API, Worker | no |
| `Push:ServiceAccountFile` | PushWorker | the path isn't, the file is: the Firebase service account's private key. Save it next to the project as `appsecrets.firebase.json` and put that name in `appsecrets.json` (both git-ignored) |
| `Email:Username`, `Email:Password` | EmailWorker | **yes**: `appsecrets.json` next to the project (git-ignored) or environment variables |
| `Sms:Provider` | SmsWorker | no: `Logging` (the default, logs instead of sending) or `Custom` (register your own `ISmsSenderService`) |
| `WhatsApp:Provider`, `WhatsApp:ApiUrl` | WhatsAppWorker | no: `Logging` (default), `CloudApi` or `Custom` |
| `WhatsApp:ApiToken` | WhatsAppWorker | **yes** |

## Architecture

```
GM.Notifications.Sample.Domain/          # channel aggregates, preferences/contacts/devices, inbox
GM.Notifications.Sample.Application/      # CQRS commands + queries (GM.Mediator handlers), integration events
GM.Notifications.Sample.Common/           # shared resources & localized exceptions
GM.Notifications.Sample.Infrastructure/   # channel sender wiring, messaging integration
GM.Notifications.Sample.Persistence/      # ApplicationDbContext, EF configs, migrations, seeding
GM.Notifications.Sample.API/              # HTTP API + composition root
GM.Notifications.Sample.EmailWorker/      # delivers pending Email notifications
GM.Notifications.Sample.SmsWorker/        # delivers pending SMS notifications
GM.Notifications.Sample.WhatsAppWorker/   # delivers pending WhatsApp notifications
GM.Notifications.Sample.PushWorker/       # delivers pending Push notifications
GM.Notifications.Sample.SlackWorker/      # delivers pending Slack notifications
GM.Notifications.Sample.Consumer.Worker/  # RabbitMQ consumer: events -> notifications
GM.Notifications.Sample.Worker/           # GM.Messaging inbox worker: ingested events -> notifications
tests/GM.Notifications.Sample.Tests/      # xUnit tests: aggregates, API end-to-end (admin, health, preferences, devices), inbox handlers
docs/events.md                            # the integration events Notifications consumes
```

Dependencies flow inward: Domain has no infrastructure dependencies; Application depends on Domain;
Persistence and Infrastructure implement outward concerns; the API and workers are composition roots.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- **PostgreSQL**, and **RabbitMQ** for the event consumer. Quick local instances:
  ```bash
  docker run --name gm-notif-db -e POSTGRES_PASSWORD=123456 -p 5432:5432 -d postgres
  docker run --name gm-rabbit -p 5672:5672 -p 15672:15672 -d rabbitmq:management
  ```

## Running

1. Check the connection strings in each project's `appsettings.json`
   (`ConnectionStrings:ApplicationDatabase`, and `ConnectionStrings:SubjectKeys`, shared with the
   Identity sample). The API applies migrations and seeds on startup.
2. Run the API:
   ```bash
   dotnet run --project GM.Notifications.Sample.API
   ```
3. Run one or more channel workers to actually deliver queued notifications, e.g.:
   ```bash
   dotnet run --project GM.Notifications.Sample.EmailWorker
   ```
   Configure the channel first — e.g. the `Email` section (`SmtpHost`, `Username`, `Password`, …)
   in the EmailWorker's `appsettings.json`. The provided values are **local/example placeholders**;
   put your own user name and password in an `appsecrets.json` next to it, which git ignores:
   `{ "Email": { "Username": "…", "Password": "…", "FromAddress": "…" } }`. Gmail wants an
   [app password](https://myaccount.google.com/apppasswords), not the account's own.

## Testing

```bash
dotnet test
```

The end-to-end tests host the API in-process (GM.Testing's `GmWebApplicationFactory`) and need
PostgreSQL on `localhost:5432` (the connection strings in the API's `appsettings.json`); without it they
no-op. CI runs them against a PostgreSQL service container.

## License

MIT — see [LICENSE](LICENSE).
