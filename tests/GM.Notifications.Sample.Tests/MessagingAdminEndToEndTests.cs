using System.Net;
using GM.Notifications.Sample.Persistence.Context;
using GM.Testing.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GM.Notifications.Sample.Tests;

/// <summary>
/// End-to-end tests for GM.Messaging's inbox admin endpoints (<c>MapGMMessagingAdmin</c>) on the API. The sample
/// leaves authorization to the service, so they're mapped with <c>AllowAnonymous</c>: no token is needed. Requires
/// PostgreSQL; no-ops if it isn't reachable.
/// </summary>
public sealed class MessagingAdminEndToEndTests : IAsyncLifetime
{
    private static readonly Uri Inbox = new("/admin/messaging/inbox", UriKind.Relative);
    private static readonly Uri InboxDeadLetters = new("/admin/messaging/inbox/dead-letters", UriKind.Relative);

    private readonly GmWebApplicationFactory<Program> _factory = new();
    private bool _infraReady;

    public async Task InitializeAsync()
    {
        try
        {
            // Starting the host migrates the database; if it can't connect, Postgres isn't there.
            using var scope = _factory.Services.CreateScope();
            _infraReady = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.CanConnectAsync();
        }
        catch
        {
            _infraReady = false; // Postgres unavailable — tests will no-op.
        }
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task InboxBacklog_IsServedWithoutAToken()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(Inbox);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"pending\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InboxDeadLetters_AreListedWithoutAToken()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(InboxDeadLetters);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("[", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutboxEndpoints_AreNotMapped_BecauseThisServiceOnlyConsumes()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/admin/messaging/outbox", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
