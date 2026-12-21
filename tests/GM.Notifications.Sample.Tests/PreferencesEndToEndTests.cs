using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GM.Notifications.Domain.Enums;
using GM.Notifications.Sample.Domain.SeedWork;
using GM.Notifications.Sample.Persistence.Context;
using GM.Testing.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using UserContact = GM.Notifications.Sample.Domain.BoundedContext.PreferenceBoundedContext.UserContactAggregate.UserContact;

namespace GM.Notifications.Sample.Tests;

/// <summary>
/// End-to-end tests for the preferences, devices and notify endpoints, against the real database. Authentication is a
/// test scheme in place of Identity's introspection (<see cref="TestAuthenticationHandler"/>). Requires PostgreSQL;
/// no-ops if it isn't reachable.
/// </summary>
public sealed class PreferencesEndToEndTests : IAsyncLifetime
{
    private static readonly Uri Preferences = new("/api/v1/notifications/preferences", UriKind.Relative);
    private static readonly Uri Devices = new("/api/v1/notifications/devices", UriKind.Relative);
    private static readonly Uri Notify = new("/api/v1/notifications/notify", UriKind.Relative);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly GmWebApplicationFactory<Program> _factory =
        new GmWebApplicationFactory<Program>().WithEnvironment("Development").WithTestAuthentication();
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
            _infraReady = false; // Postgres unavailable: tests will no-op.
        }
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Preferences_WithoutAToken_AreUnauthorized()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient();

        using var get = await client.GetAsync(Preferences);
        using var put = await client.PutAsJsonAsync(Preferences, new { preferences = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, put.StatusCode);
    }

    [Fact]
    public async Task Preferences_ForANewUser_AreTheCategoryDefaults_AndNoChannelIsEligible()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient().As(Guid.NewGuid());

        var body = await client.GetFromJsonAsync<PreferencesBody>(Preferences, Json);

        Assert.NotNull(body);
        Assert.True(Cell(body, "order_updates", "push") is { Enabled: true, IsDefault: true });
        Assert.True(Cell(body, "order_updates", "email") is { Enabled: true, IsDefault: true });
        Assert.True(Cell(body, "order_updates", "sms") is { Enabled: false });
        Assert.True(Cell(body, "promotions", "push") is { Enabled: false, IsDefault: true });
        Assert.DoesNotContain(body.Preferences, p => p.Category == "account"); // mandatory: never a toggle
        Assert.Equal(4, body.Channels.Count);
        Assert.Equal("no_push_device", body.Channels["push"].Reason);
        Assert.Equal("email_missing", body.Channels["email"].Reason);
        Assert.All(body.Channels.Values, c => Assert.False(c.Eligible));
    }

    [Fact]
    public async Task UpdatePreferences_UsesTheUserFromTheToken_NotTheGatewayHeader()
    {
        if (!_infraReady) return;
        var tokenUser = Guid.NewGuid();
        var headerUser = Guid.NewGuid();
        using var client = _factory.CreateClient().As(tokenUser);
        client.DefaultRequestHeaders.Add("X-GM-User-Id", headerUser.ToString());

        using var response = await client.PutAsJsonAsync(Preferences, new
        {
            preferences = new[] { new { category = "promotions", channel = "push", enabled = true } },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<PreferencesBody>(Json);
        Assert.True(Cell(body!, "promotions", "push") is { Enabled: true, IsDefault: false });

        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.True(await unitOfWork.NotificationPreferenceRepository.ExistsAsync(p => p.UserId == tokenUser));
        Assert.False(await unitOfWork.NotificationPreferenceRepository.ExistsAsync(p => p.UserId == headerUser));
    }

    [Theory]
    [InlineData("account", "email")]   // mandatory category
    [InlineData("no_such_category", "push")]
    [InlineData("order_updates", "pigeon")]
    public async Task UpdatePreferences_RejectsUnknownOrMandatoryCells(string category, string channel)
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient().As(Guid.NewGuid());

        using var response = await client.PutAsJsonAsync(Preferences, new
        {
            preferences = new[] { new { category, channel, enabled = true } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdatePreferences_TurningWhatsAppOn_RecordsTheOptIn()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        using var client = _factory.CreateClient().As(userId);

        using var response = await client.PutAsJsonAsync(Preferences, new
        {
            preferences = new[] { new { category = "order_updates", channel = "whatsapp", enabled = true } },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var contact = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .UserContactRepository.FirstOrDefaultAsync(c => c.UserId == userId, true);
        Assert.NotNull(contact?.WhatsAppOptInAtUtc);
    }

    [Fact]
    public async Task UpsertDevice_CreatesThenUpdates_AndMakesPushEligible()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient().As(Guid.NewGuid());
        var device = DeviceBody("install-1", NewToken());

        var first = await (await client.PutAsJsonAsync(Devices, device)).Content.ReadFromJsonAsync<UpsertBody>(Json);
        var second = await (await client.PutAsJsonAsync(Devices, device)).Content.ReadFromJsonAsync<UpsertBody>(Json);
        var preferences = await client.GetFromJsonAsync<PreferencesBody>(Preferences, Json);

        Assert.True(first!.Created);
        Assert.False(second!.Created);
        Assert.Equal(first.Id, second.Id);
        Assert.True(preferences!.Channels["push"].Eligible);
    }

    [Fact]
    public async Task UpsertDevice_ATokenTakenByAnotherInstall_MovesToIt()
    {
        if (!_infraReady) return;
        var firstUser = Guid.NewGuid();
        var token = NewToken();
        using (var client = _factory.CreateClient().As(firstUser))
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(Devices, DeviceBody("old-install", token))).StatusCode);

        using (var client = _factory.CreateClient().As(Guid.NewGuid()))
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(Devices, DeviceBody("new-install", token))).StatusCode);

        using var scope = _factory.Services.CreateScope();
        var devices = scope.ServiceProvider.GetRequiredService<IUnitOfWork>().UserDeviceRepository;
        var old = await devices.FirstOrDefaultAsync(d => d.UserId == firstUser && d.DeviceId == "old-install", true);
        Assert.NotNull(old);
        Assert.Null(old.PushToken);
        Assert.Equal(1, await devices.CountAsync(d => d.PushToken == token));
    }

    [Fact]
    public async Task UpsertDevice_RejectsAnUnknownPlatform()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient().As(Guid.NewGuid());

        using var response = await client.PutAsJsonAsync(Devices, new
        {
            deviceId = "x", platform = "symbian", pushToken = (string?)null, osPermission = "granted", appVersion = "1.0",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteDevice_RemovesIt_AndRepeatingIsHarmless()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        using var client = _factory.CreateClient().As(userId);
        await client.PutAsJsonAsync(Devices, DeviceBody("install-1", NewToken()));

        using var first = await client.DeleteAsync(new Uri($"{Devices}/install-1", UriKind.Relative));
        using var second = await client.DeleteAsync(new Uri($"{Devices}/install-1", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .UserDeviceRepository.ExistsAsync(d => d.UserId == userId));
    }

    [Fact]
    public async Task Notify_QueuesOnTheEnabledEligibleChannels_AndRecordsTheSkips()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        using var client = _factory.CreateClient().As(userId);
        await client.PutAsJsonAsync(Devices, DeviceBody("install-1", NewToken()));
        await SeedVerifiedEmailAsync(userId, "user@example.com");
        // SMS turned on, but there is no phone: skipped with a reason.
        await client.PutAsJsonAsync(Preferences, new
        {
            preferences = new[] { new { category = "order_updates", channel = "sms", enabled = true } },
        });

        using var response = await client.PostAsJsonAsync(Notify, new
        {
            userId, category = "order_updates", templateKey = "order_shipped",
            data = new Dictionary<string, string> { ["orderId"] = "42" },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var push = Assert.Single(await unitOfWork.PushNotificationRepository.FindAsync(p => p.UserId == userId, true));
        Assert.Equal("შეკვეთა #42 გამოგზავნილია.", push.Body); // Georgian: the default language
        Assert.Contains("gmnotifications://orders/42", push.Data, StringComparison.Ordinal);
        Assert.Equal("order_updates", push.Category);
        var email = Assert.Single(await unitOfWork.EmailNotificationRepository.FindAsync(e => e.UserId == userId, true));
        Assert.Equal("user@example.com", email.To);
        var skipped = Assert.Single(await unitOfWork.SkippedNotificationRepository.FindAsync(s => s.UserId == userId, true));
        Assert.Equal(NotificationChannel.Sms, skipped.Channel);
        Assert.Equal("phone_missing", skipped.Reason);
    }

    [Fact]
    public async Task Notify_OutsideDevelopment_IsNotFound()
    {
        if (!_infraReady) return;
        await using var factory = new GmWebApplicationFactory<Program>().WithEnvironment("Production").WithTestAuthentication();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Notify, new
        {
            userId = Guid.NewGuid(), category = "order_updates", templateKey = "order_shipped",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task SeedVerifiedEmailAsync(Guid userId, string email)
    {
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var contact = UserContact.Create(userId, DateTime.UtcNow);
        contact.SetEmail(email, verified: true, DateTime.UtcNow);
        await unitOfWork.UserContactRepository.AddAsync(contact);
        await unitOfWork.SaveChangesAsync();
    }

    private static object DeviceBody(string deviceId, string token) => new
    {
        deviceId, platform = "ios", pushToken = token, osPermission = "granted", appVersion = "1.0.0",
    };

    private static string NewToken() => $"ExponentPushToken[{Guid.NewGuid():N}]";

    private static PreferenceCell Cell(PreferencesBody body, string category, string channel) =>
        body.Preferences.Single(p => p.Category == category && p.Channel == channel);

    private sealed record PreferencesBody(Dictionary<string, EligibilityCell> Channels, List<PreferenceCell> Preferences);

    private sealed record EligibilityCell(bool Eligible, string? Reason);

    private sealed record PreferenceCell(string Category, string Channel, bool Enabled, bool IsDefault);

    private sealed record UpsertBody(Guid Id, bool Created);
}
