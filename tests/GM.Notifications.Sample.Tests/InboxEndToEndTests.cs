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
/// End-to-end tests for the user's notification list, against the real database. Requires PostgreSQL; no-ops if it
/// isn't reachable. The pushes are stored as failed, so a running push worker leaves them alone.
/// </summary>
public sealed class InboxEndToEndTests : IAsyncLifetime
{
    private static readonly Uri Inbox = new("/api/v1/notifications/inbox", UriKind.Relative);
    private static readonly Uri UnreadCount = new("/api/v1/notifications/inbox/unread-count", UriKind.Relative);
    private static readonly Uri ReadAll = new("/api/v1/notifications/inbox/read", UriKind.Relative);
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
    public async Task Inbox_WithoutAToken_IsUnauthorized()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync(Inbox);
        using var unread = await client.GetAsync(UnreadCount);
        using var read = await client.PutAsync(Read(Guid.NewGuid()), null);
        using var readAll = await client.PutAsync(ReadAll, null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unread.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, readAll.StatusCode);
    }

    [Fact]
    public async Task Inbox_ListsOnlyTheUsersOwn_PagedWithTheTotal()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        await StoreAsync(Push(userId, "one"), Push(userId, "two"), Push(userId, "three"), Push(Guid.NewGuid(), "someone else's"));
        using var client = _factory.CreateClient().As(userId);

        using var response = await client.GetAsync(new Uri($"{Inbox}?currentPage=1&pageSize=2", UriKind.Relative));
        var first = await response.Content.ReadFromJsonAsync<List<Item>>(Json);
        var second = await client.GetFromJsonAsync<List<Item>>(new Uri($"{Inbox}?currentPage=2&pageSize=2", UriKind.Relative), Json);

        Assert.Equal(2, first!.Count);
        Assert.Single(second!);
        Assert.Equal(["one", "three", "two"], first.Concat(second!).Select(i => i.Title).Order(StringComparer.Ordinal));
        Assert.All(first, i => Assert.Null(i.ReadAtUtc));
        using var paging = JsonDocument.Parse(response.Headers.GetValues("X-Pagination").Single());
        Assert.Equal(3, paging.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, paging.RootElement.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task APushSentToTwoDevices_IsListedOnce_AndReadOnBoth()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var correlationId = Guid.NewGuid().ToString();
        await StoreAsync(Push(userId, "same", correlationId), Push(userId, "same", correlationId));
        using var client = _factory.CreateClient().As(userId);

        var item = Assert.Single(await ListAsync(client));
        using var read = await client.PutAsync(Read(item.Id), null);

        Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);
        var rows = await RowsAsync(userId);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.NotNull(r.ReadAtUtc));
    }

    [Fact]
    public async Task MarkRead_ReadsOnlyThatOne_AndRepeatingKeepsTheFirstTime()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        await StoreAsync(Push(userId, "one"), Push(userId, "two"));
        using var client = _factory.CreateClient().As(userId);
        var target = (await ListAsync(client)).Single(i => i.Title == "one");

        using var first = await client.PutAsync(Read(target.Id), null);
        var readAt = (await ListAsync(client)).Single(i => i.Title == "one").ReadAtUtc;
        using var again = await client.PutAsync(Read(target.Id), null);
        var after = await ListAsync(client);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.NotNull(readAt);
        Assert.Equal(readAt, after.Single(i => i.Title == "one").ReadAtUtc);
        Assert.Null(after.Single(i => i.Title == "two").ReadAtUtc);
    }

    [Fact]
    public async Task MarkRead_ForAnotherUsersNotification_IsNotFound_AndChangesNothing()
    {
        if (!_infraReady) return;
        var owner = Guid.NewGuid();
        await StoreAsync(Push(owner, "private"));
        var id = (await RowsAsync(owner)).Single().Id;
        using var client = _factory.CreateClient().As(Guid.NewGuid());

        using var response = await client.PutAsync(Read(id), null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null((await RowsAsync(owner)).Single().ReadAtUtc);
    }

    [Fact]
    public async Task MarkAllRead_ReadsEverythingOfThatUserOnly()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var other = Guid.NewGuid();
        await StoreAsync(Push(userId, "one"), Push(userId, "two"), Push(other, "other"));
        using var client = _factory.CreateClient().As(userId);

        using var response = await client.PutAsync(ReadAll, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.All(await ListAsync(client), i => Assert.NotNull(i.ReadAtUtc));
        Assert.Null((await RowsAsync(other)).Single().ReadAtUtc);
    }

    [Fact]
    public async Task UnreadCount_CountsEachOfTheUsersNotificationsOnce_UntilItIsRead()
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        var correlationId = Guid.NewGuid().ToString();
        await StoreAsync(Push(userId, "one"), Push(userId, "same", correlationId), Push(userId, "same", correlationId),
            Push(Guid.NewGuid(), "someone else's"));
        using var client = _factory.CreateClient().As(userId);

        Assert.Equal(2, await UnreadAsync(client));
        using var read = await client.PutAsync(Read((await ListAsync(client)).Single(i => i.Title == "same").Id), null);
        Assert.Equal(1, await UnreadAsync(client));
        using var readAll = await client.PutAsync(ReadAll, null);
        Assert.Equal(0, await UnreadAsync(client));
    }

    [Theory]
    [InlineData("""{"category":"order_updates","url":"app://orders/7"}""", "app://orders/7")]
    [InlineData("""{"category":"reminders"}""", null)]
    [InlineData("not json", null)]
    [InlineData(null, null)]
    public async Task AnItem_CarriesTheLinkOfItsPush(string? data, string? url)
    {
        if (!_infraReady) return;
        var userId = Guid.NewGuid();
        await StoreAsync(Push(userId, "one", data: data));
        using var client = _factory.CreateClient().As(userId);

        Assert.Equal(url, Assert.Single(await ListAsync(client)).Url);
    }

    private static async Task<int> UnreadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Unread>(UnreadCount, Json))!.Count;

    private static Uri Read(Guid id) => new($"{Inbox}/{id}/read", UriKind.Relative);

    private static PushNotification Push(Guid userId, string title, string? correlationId = null, string? data = null)
    {
        var push = PushNotification.Create($"ExponentPushToken[{Guid.NewGuid():N}]", title, "body", 3, data, null, correlationId, userId);
        push.SetOrigin("reminders", "appointment_reminder");
        push.MarkPermanentlyFailed("test", DateTime.UtcNow);
        return push;
    }

    private static async Task<List<Item>> ListAsync(HttpClient client) => (await client.GetFromJsonAsync<List<Item>>(Inbox, Json))!;

    private async Task StoreAsync(params PushNotification[] pushes)
    {
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.PushNotificationRepository.AddRangeAsync(pushes);
        await unitOfWork.SaveChangesAsync();
    }

    private async Task<List<PushNotification>> RowsAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .PushNotificationRepository.FindAsync(p => p.UserId == userId, true);
    }

    private sealed record Item(Guid Id, string Title, string Body, string? Category, string? Url, DateTime CreatedAtUtc, DateTime? ReadAtUtc);

    private sealed record Unread(int Count);
}
