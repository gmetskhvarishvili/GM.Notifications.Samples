extern alias worker;

using GM.Messaging.Persistence.Inbox;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Domain.Preferences;
using GM.Notifications.Sample.Application.Events.Orders;
using GM.Notifications.Sample.Application.Events.Otp;
using GM.Notifications.Sample.Application.Events.Onboarding;
using GM.Notifications.Sample.Application.Events.Support;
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

    [Theory]
    [InlineData("specialist", "new", "jobs")]
    [InlineData("specialist", "cancelled", "jobs")]
    [InlineData("specialist", "approved", "jobs")]
    [InlineData("specialist", "autoApproved", "jobs")]
    [InlineData("specialist", "reported", "jobs")]
    [InlineData("specialist", "changeAccepted", "jobs")]
    [InlineData("specialist", "changeDeclined", "jobs")]
    [InlineData("specialist", "changeExpired", "jobs")]
    [InlineData("customer", "accepted", "orders")]
    [InlineData("customer", "declined", "orders")]
    [InlineData("customer", "onTheWay", "orders")]
    [InlineData("customer", "started", "orders")]
    [InlineData("customer", "finished", "orders")]
    [InlineData("customer", "cancelled", "orders")]
    [InlineData("customer", "cancelledAfterChange", "orders")]
    [InlineData("customer", "changeProposed", "orders")]
    [InlineData("customer", "changeWithdrawn", "orders")]
    [InlineData("specialist", "detailsChanged", "jobs")]
    public async Task OrderStatusChanged_IsInTheListOnce_EvenWithoutAPhone(string role, string status, string page)
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        await UseLanguageAsync(userId, "en");

        await TwiceAsync<OrderStatusChangedIntegrationEvent, OrderStatusChangedInboxHandler>(
            new OrderStatusChangedIntegrationEvent(orderId, 1048, userId, role, status, "Cleaning") { UserId = Guid.NewGuid() });

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var entry = Assert.Single(await unitOfWork.PushNotificationRepository.FindAsync(p => p.UserId == userId, true));
            Assert.Equal(NotificationStatus.Failed, entry.Status); // nothing for the push worker
            Assert.Equal("order_updates", entry.Category);
            Assert.NotEmpty(entry.Title);
            Assert.Contains("#1048", entry.Body, StringComparison.Ordinal);
            Assert.Contains("Cleaning", entry.Body, StringComparison.Ordinal);
            Assert.DoesNotContain("{", entry.Body, StringComparison.Ordinal);
            Assert.Contains($"{page}/{orderId}", entry.Data!, StringComparison.Ordinal);
            Assert.False(await unitOfWork.EmailNotificationRepository.ExistsAsync(e => e.UserId == userId));
        });
    }

    [Theory]
    [InlineData("customer", "orders")]
    [InlineData("specialist", "jobs")]
    public async Task OrderReminder_SaysTheTimeInGeorgia_AsAReminder(string role, string page)
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        await UseLanguageAsync(userId, "en");

        await TwiceAsync<OrderStatusChangedIntegrationEvent, OrderStatusChangedInboxHandler>(
            new OrderStatusChangedIntegrationEvent(orderId, 1048, userId, role, "reminder", "Cleaning")
            {
                AppointmentAt = new DateTime(2027, 1, 5, 21, 30, 0, DateTimeKind.Utc)
            });

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var entry = Assert.Single(await unitOfWork.PushNotificationRepository.FindAsync(p => p.UserId == userId, true));
            Assert.Equal("reminders", entry.Category);
            Assert.Equal("Cleaning at 01:30, order #1048.", entry.Body);
            Assert.Contains($"{page}/{orderId}", entry.Data!, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("customer", "rescheduled", "Cleaning is now on 06.01.2027 at 01:30, order #1048.", "orders/")]
    [InlineData("specialist", "rescheduled", "Cleaning is now on 06.01.2027 at 01:30, order #1048.", "jobs/")]
    [InlineData("customer", "reassigned", "Levan comes on 06.01.2027 at 01:30: Cleaning, order #1048. You pay the same.", "orders/")]
    [InlineData("specialist", "reassigned", "Order #1048 (Cleaning) was given to another specialist. You don't have to do it.", null)]
    public async Task WhatStaffChanged_SaysWhenAndWho(string role, string status, string text, string? page)
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        await UseLanguageAsync(userId, "en");

        await TwiceAsync<OrderStatusChangedIntegrationEvent, OrderStatusChangedInboxHandler>(
            new OrderStatusChangedIntegrationEvent(Guid.NewGuid(), 1048, userId, role, status, "Cleaning")
            {
                AppointmentAt = new DateTime(2027, 1, 5, 21, 30, 0, DateTimeKind.Utc), SpecialistName = "Levan"
            });

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var entry = Assert.Single(await unitOfWork.PushNotificationRepository.FindAsync(p => p.UserId == userId, true));
            Assert.Equal(("order_updates", text), (entry.Category, entry.Body));
            // Whoever lost the job can't open it any more.
            if (page is null) Assert.DoesNotContain("jobs/", entry.Data ?? "", StringComparison.Ordinal);
            else Assert.Contains(page, entry.Data!, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task OrderStatusChanged_IsPushedToAPhoneThatTakesIt_WithoutASecondEntry()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var token = $"ExponentPushToken[{Guid.NewGuid():N}]";
        // Rolled back below: a running push worker would otherwise try to deliver to the made-up token.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.UserDeviceRepository.AddAsync(UserDevice.Create(userId, "install-1", DevicePlatform.Android,
            token, PushPermissionStatus.Granted, "1.0", DateTime.UtcNow));
        await unitOfWork.SaveChangesAsync();

        await ActivatorUtilities.CreateInstance<OrderStatusChangedInboxHandler>(scope.ServiceProvider).HandleAsync(
            new OrderStatusChangedIntegrationEvent(Guid.NewGuid(), 7, userId, "customer", "accepted", "Cleaning"), CancellationToken.None);

        var push = Assert.Single(await unitOfWork.PushNotificationRepository.FindAsync(p => p.UserId == userId, true));
        Assert.Equal(NotificationStatus.Pending, push.Status);
        Assert.Equal(token, push.DeviceToken);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task OrderStatusChanged_ToAnUnknownStatus_IsIgnored()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        await TwiceAsync<OrderStatusChangedIntegrationEvent, OrderStatusChangedInboxHandler>(
            new OrderStatusChangedIntegrationEvent(Guid.NewGuid(), 7, userId, "customer", "teleported", null));
        await WithUnitOfWorkAsync(async unitOfWork =>
            Assert.False(await unitOfWork.PushNotificationRepository.ExistsAsync(p => p.UserId == userId)));
    }

    [Theory]
    [InlineData("answered")]
    [InlineData("closed")]
    public async Task SupportTicketUpdated_IsInTheListOnce_AndLinksToTheTicket(string status)
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var ticketId = Guid.NewGuid();
        await UseLanguageAsync(userId, "en");

        await TwiceAsync<SupportTicketUpdatedIntegrationEvent, SupportTicketUpdatedInboxHandler>(
            new SupportTicketUpdatedIntegrationEvent(ticketId, 1007, userId, "customer", status) { UserId = Guid.NewGuid() });

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var entry = Assert.Single(await unitOfWork.PushNotificationRepository.FindAsync(p => p.UserId == userId, true));
            Assert.Equal("support", entry.Category);
            Assert.NotEmpty(entry.Title);
            Assert.Contains("#1007", entry.Body, StringComparison.Ordinal);
            Assert.DoesNotContain("{", entry.Body, StringComparison.Ordinal);
            Assert.Contains($"support/{ticketId}", entry.Data!, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("approved")]
    [InlineData("rejected")]
    public async Task SpecialistApplicationDecided_IsInTheListOnce_AndLinksToTheApplication(string status)
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var applicationId = Guid.NewGuid();
        await UseLanguageAsync(userId, "en");

        await TwiceAsync<SpecialistApplicationDecidedIntegrationEvent, SpecialistApplicationDecidedInboxHandler>(
            new SpecialistApplicationDecidedIntegrationEvent(applicationId, userId, status) { UserId = Guid.NewGuid() });

        await WithUnitOfWorkAsync(async unitOfWork =>
        {
            var entry = Assert.Single(await unitOfWork.PushNotificationRepository.FindAsync(p => p.UserId == userId, true));
            Assert.Equal("support", entry.Category);
            Assert.NotEmpty(entry.Title);
            Assert.DoesNotContain("{", entry.Body, StringComparison.Ordinal);
            Assert.Contains($"application/{applicationId}", entry.Data!, StringComparison.Ordinal);
        });
    }

    private Task UseLanguageAsync(Guid userId, string language) =>
        TwiceAsync<UserLanguageChangedIntegrationEvent, UserLanguageChangedInboxHandler>(
            new UserLanguageChangedIntegrationEvent(language) { UserId = userId });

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
