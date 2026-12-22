extern alias worker;

using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Domain.Preferences;
using GM.Notifications.Sample.Application.Events.Otp;
using GM.Notifications.Sample.Application.Events.Users;
using GM.Notifications.Sample.Domain.SeedWork;
using GM.Notifications.Sample.Persistence.Context;
using GM.Testing.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using worker::GM.Notifications.Sample.Worker.InboxHandlers;
using PushNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate.PushNotification;
using UserDevice = GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserDeviceAggregate.UserDevice;

namespace GM.Notifications.Sample.Tests;

/// <summary>
/// Runs the inbox handlers against the real database, each event twice (as a replay would), in a fresh scope each
/// time like separate inbox runs, and checks the second run changes nothing. Requires PostgreSQL; no-ops without it.
/// </summary>
public sealed class InboxHandlerIdempotencyTests : IAsyncLifetime
{
    private readonly GmWebApplicationFactory<Program> _factory = new();
    private bool _infraReady;

    public async Task InitializeAsync()
    {
        try
        {
            using var scope = _factory.Services.CreateScope();
            _infraReady = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.CanConnectAsync();
        }
        catch
        {
            _infraReady = false;
        }
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task UserRegistered_StoresTheContact_SendsOneWelcome_AndAppliesMarketingConsent()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var email = $"{userId:N}@example.com";
        var @event = new UserRegisteredIntegrationEvent(email, "nino", "+995555000111")
        {
            UserId = userId,
            Consents = [new RegisteredConsent("marketing", "1.0")],
        };

        await TwiceAsync<UserRegisteredIntegrationEvent, UserRegisteredInboxHandler>(@event);

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var contact = await unitOfWork.UserContactRepository.FirstOrDefaultAsync(c => c.UserId == userId, true);
            Assert.NotNull(contact);
            Assert.Equal(email, contact.Email);
            Assert.False(contact.EmailVerified);
            Assert.Equal("+995555000111", contact.Phone);

            var welcome = Assert.Single(await unitOfWork.EmailNotificationRepository.FindAsync(e => e.UserId == userId, true));
            Assert.Equal("welcome", welcome.TemplateKey);
            Assert.Equal("account", welcome.Category);
            Assert.Contains("nino", welcome.Body, StringComparison.Ordinal);

            var promotions = await unitOfWork.NotificationPreferenceRepository.FindAsync(
                p => p.UserId == userId && p.Category == "promotions", true);
            Assert.Equal(2, promotions.Count); // push and email, opted in
            Assert.All(promotions, p => Assert.True(p.Enabled));
        });
    }

    [Fact]
    public async Task UserConfirmed_ByWhatsApp_VerifiesThePhone_ButIsNotAWhatsAppOptIn()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var @event = new UserConfirmedIntegrationEvent("+995555000222", 2) { UserId = userId };

        await TwiceAsync<UserConfirmedIntegrationEvent, UserConfirmedInboxHandler>(@event);

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var contact = await unitOfWork.UserContactRepository.FirstOrDefaultAsync(c => c.UserId == userId, true);
            Assert.NotNull(contact);
            Assert.True(contact.PhoneVerified);
            Assert.False(contact.WhatsAppOptIn);
            var acknowledgement = Assert.Single(await unitOfWork.WhatsAppNotificationRepository.FindAsync(w => w.UserId == userId, true));
            Assert.Equal("contact_confirmed", acknowledgement.TemplateName);
        });
    }

    [Fact]
    public async Task OtpGenerated_QueuesTheCodeOnce_OnTheRequestedChannel()
    {
        if (!_infraReady) return;
        var phone = $"+9955{Random.Shared.Next(10_000_000, 99_999_999)}";
        var @event = new OtpGeneratedIntegrationEvent(phone, 1, "login", "Your code is 123456");

        await TwiceAsync<OtpGeneratedIntegrationEvent, OtpGeneratedInboxHandler>(@event);

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var sms = Assert.Single(await unitOfWork.SmsNotificationRepository.FindAsync(s => s.PhoneNumber == phone, true));
            Assert.Equal("Your code is 123456", sms.Body);
            Assert.Null(sms.UserId); // sent before the user is known
        });
    }

    [Fact]
    public async Task OtpGenerated_ForEmail_QueuesAnEmail()
    {
        if (!_infraReady) return;
        var email = $"{Guid.NewGuid():N}@example.com";

        await TwiceAsync<OtpGeneratedIntegrationEvent, OtpGeneratedInboxHandler>(
            new OtpGeneratedIntegrationEvent(email, 0, "confirm_user", "123456"));

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var queued = Assert.Single(await unitOfWork.EmailNotificationRepository.FindAsync(e => e.To == email, true));
            Assert.Contains("123456", queued.Body, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task OtpGenerated_ForWhatsApp_QueuesAWhatsAppMessage()
    {
        if (!_infraReady) return;
        var phone = $"+9955{Random.Shared.Next(10_000_000, 99_999_999)}";

        await TwiceAsync<OtpGeneratedIntegrationEvent, OtpGeneratedInboxHandler>(
            new OtpGeneratedIntegrationEvent(phone, 2, "confirm_user", "123456"));

        await WithUnitOfWorkAsync(async unitOfWork =>
            Assert.Single(await unitOfWork.WhatsAppNotificationRepository.FindAsync(w => w.PhoneNumber == phone, true)));
    }

    [Fact]
    public async Task SessionRevoked_RemovesTheDevice_AndTolerantlyRepeats()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            await unitOfWork.UserDeviceRepository.AddAsync(UserDevice.Create(userId, "install-9", DevicePlatform.Android,
                $"ExponentPushToken[{Guid.NewGuid():N}]", PushPermissionStatus.Granted, "1.0", DateTime.UtcNow));
            await unitOfWork.SaveChangesAsync();
        });

        await TwiceAsync<SessionRevokedIntegrationEvent, SessionRevokedInboxHandler>(
            new SessionRevokedIntegrationEvent("install-9") { UserId = userId });

        await WithUnitOfWorkAsync(async unitOfWork =>
            Assert.False(await unitOfWork.UserDeviceRepository.ExistsAsync(d => d.UserId == userId)));
    }

    [Fact]
    public async Task UserDeleted_ErasesEverythingAboutTheUser()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        await TwiceAsync<UserRegisteredIntegrationEvent, UserRegisteredInboxHandler>(
            new UserRegisteredIntegrationEvent($"{userId:N}@example.com", "gio", null) { UserId = userId });
        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            await unitOfWork.PushNotificationRepository.AddAsync(PushNotification.Create(
                $"ExponentPushToken[{Guid.NewGuid():N}]", "t", "b", 3, null, null, null, userId));
            await unitOfWork.SaveChangesAsync();
        });

        await TwiceAsync<UserDeletedIntegrationEvent, UserDeletedInboxHandler>(new UserDeletedIntegrationEvent { UserId = userId });

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            Assert.False(await unitOfWork.UserContactRepository.ExistsAsync(c => c.UserId == userId));
            Assert.False(await unitOfWork.NotificationPreferenceRepository.ExistsAsync(p => p.UserId == userId));
            Assert.False(await unitOfWork.EmailNotificationRepository.ExistsAsync(e => e.UserId == userId));
            Assert.False(await unitOfWork.PushNotificationRepository.ExistsAsync(p => p.UserId == userId));
        });
    }

    [Fact]
    public async Task ContactAndLanguageChanges_Apply_AndAnOlderChangeIsIgnored()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await TwiceAsync<UserContactChangedIntegrationEvent, UserContactChangedInboxHandler>(
            new UserContactChangedIntegrationEvent("new@example.com", true, "+995555000333", true) { UserId = userId, OccurredAtUtc = now });
        await TwiceAsync<UserContactChangedIntegrationEvent, UserContactChangedInboxHandler>(
            new UserContactChangedIntegrationEvent("old@example.com", false, null, false) { UserId = userId, OccurredAtUtc = now.AddMinutes(-5) });
        await TwiceAsync<UserLanguageChangedIntegrationEvent, UserLanguageChangedInboxHandler>(
            new UserLanguageChangedIntegrationEvent("ru") { UserId = userId });

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var contact = await unitOfWork.UserContactRepository.FirstOrDefaultAsync(c => c.UserId == userId, true);
            Assert.NotNull(contact);
            Assert.Equal("new@example.com", contact.Email);
            Assert.True(contact.EmailVerified);
            Assert.True(contact.PhoneVerified);
            Assert.Equal("ru", contact.Language);
        });
    }

    private async Task TwiceAsync<TEvent, THandler>(TEvent @event)
        where TEvent : GM.Messaging.Domain.Events.IIntegrationEvent
        where THandler : IInboxHandler<TEvent>
    {
        for (var run = 0; run < 2; run++)
        {
            using var scope = _factory.Services.CreateScope();
            var handler = ActivatorUtilities.CreateInstance<THandler>(scope.ServiceProvider);
            await handler.HandleAsync(@event, CancellationToken.None);
        }
    }

    private async Task WithUnitOfWorkAsync(Func<IUnitOfWork, Task> action)
    {
        using var scope = _factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
    }
}
