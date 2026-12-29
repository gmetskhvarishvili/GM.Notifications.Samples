using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GM.Notifications.Sample.Domain.SeedWork;
using GM.Notifications.Sample.Persistence.Context;
using GM.Testing.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using PushNotification = GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.PushNotificationAggregate.PushNotification;

namespace GM.Notifications.Sample.Tests;

/// <summary>
/// What staff see and send for one user, against the real database. Requires PostgreSQL; no-ops if it isn't reachable.
/// </summary>
public sealed class UserNotificationsEndToEndTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly GmWebApplicationFactory<Program> _factory =
        new GmWebApplicationFactory<Program>().WithEnvironment("Development").WithTestAuthentication();
    private readonly Guid _userId = Guid.NewGuid();
    private HttpClient _client = null!;
    private bool _infraReady;

    public async Task InitializeAsync()
    {
        try
        {
            using var scope = _factory.Services.CreateScope();
            _infraReady = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.CanConnectAsync();
            _client = _factory.CreateClient().As(_userId);
        }
        catch
        {
            _infraReady = false; // Postgres unavailable: tests will no-op.
        }
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task AMessage_IsPushedAsWritten_AndOnlyOnceWhenRetried()
    {
        if (!_infraReady) return;
        await RegisterPhoneAsync();
        var message = new { title = "Your order", text = "We moved it to {Friday}.", messageId = Guid.NewGuid() };

        Assert.True((await SendAsync(message)).IsPushed);
        Assert.False((await SendAsync(message)).IsPushed);

        var push = Assert.Single(await PushesAsync());
        Assert.Equal(("Your order", "We moved it to {Friday}.", "support"), (push.Title, push.Body, push.Category));
    }

    [Theory]
    [InlineData(false, "no_push_device")]
    [InlineData(true, null)] // turned off by the user
    public async Task WithoutAPush_TheMessageIsStillInTheAppsList(bool hasPhone, string? reason)
    {
        if (!_infraReady) return;
        if (hasPhone)
        {
            await RegisterPhoneAsync();
            using var off = await _client.PutAsJsonAsync(Url("/api/v1/notifications/preferences"), new
            {
                preferences = new[] { new { category = "support", channel = "push", enabled = false } },
            });
            Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        }

        Assert.Equal(new SentBody(false, reason), await SendAsync(new { title = "Hello", text = "Please call us." }));

        var inbox = await _client.GetFromJsonAsync<List<InboxBody>>(Url("/api/v1/notifications/inbox"), Json);
        Assert.Equal(new InboxBody("Hello", "Please call us."), Assert.Single(inbox!));
    }

    [Fact]
    public async Task AnEmptyOrTooLongMessage_IsRefused()
    {
        if (!_infraReady) return;
        object[] bad =
        [
            new { title = "", text = "Text" },
            new { title = "Title", text = " " },
            new { title = new string('a', 101), text = "Text" },
            new { title = "Title", text = new string('a', 1001) },
            new { title = "Title" },
        ];
        foreach (var body in bad)
        {
            using var response = await _client.PostAsJsonAsync(Of("messages"), body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Empty(await PushesAsync());
    }

    [Fact]
    public async Task PreferencesAndDevices_AreTheUsersInThePath_AndHideThePushToken()
    {
        if (!_infraReady) return;
        await RegisterPhoneAsync();
        using var staff = _factory.CreateClient();

        using var preferences = await staff.GetAsync(Of("preferences"));
        Assert.True((await preferences.Content.ReadFromJsonAsync<PreferencesBody>(Json))!.Channels["push"].Eligible);

        var devices = await staff.GetStringAsync(Of("devices"));
        Assert.DoesNotContain("ExponentPushToken", devices, StringComparison.Ordinal);
        var device = Assert.Single(JsonSerializer.Deserialize<List<DeviceBody>>(devices, Json)!);
        Assert.Equal(new DeviceBody("ios", "1.0.0", "granted", true), device);

        Assert.Equal("[]", await staff.GetStringAsync(Url($"/api/v1/notifications/users/{Guid.NewGuid()}/devices")));
    }

    private static Uri Url(string path) => new(path, UriKind.Relative);

    private Uri Of(string what) => Url($"/api/v1/notifications/users/{_userId}/{what}");

    private async Task RegisterPhoneAsync()
    {
        using var response = await _client.PutAsJsonAsync(Url("/api/v1/notifications/devices"), new
        {
            deviceId = "install-1", platform = "ios", pushToken = $"ExponentPushToken[{Guid.NewGuid():N}]",
            osPermission = "granted", appVersion = "1.0.0",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<SentBody> SendAsync(object body)
    {
        using var response = await _client.PostAsJsonAsync(Of("messages"), body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SentBody>(Json))!;
    }

    private async Task<IReadOnlyList<PushNotification>> PushesAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .PushNotificationRepository.FindAsync(p => p.UserId == _userId, true)).ToList();
    }

    private sealed record SentBody(bool IsPushed, string? Reason);

    private sealed record InboxBody(string Title, string Body);

    private sealed record Eligibility(bool Eligible);

    private sealed record PreferencesBody(Dictionary<string, Eligibility> Channels);

    private sealed record DeviceBody(string Platform, string? AppVersion, string OsPermission, bool CanReceivePush);
}
