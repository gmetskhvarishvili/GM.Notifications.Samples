using System.Net;
using GM.Notifications.Sample.Persistence.Context;
using GM.Testing.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GM.Notifications.Sample.Tests;

/// <summary>
/// The API's health endpoints (mapped by GM.API's <c>UseGMServices</c>): readiness runs the database check
/// (<c>AddGMDatabaseCheck&lt;ApplicationDbContext&gt;</c>). Requires PostgreSQL; no-ops if it isn't reachable.
/// </summary>
public sealed class HealthEndToEndTests : IAsyncLifetime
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
            _infraReady = false; // Postgres unavailable — tests will no-op.
        }
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Ready_IsHealthy_WhenTheDatabaseIsReachable()
    {
        if (!_infraReady) return;
        using var client = _factory.CreateClient();

        using var live = await client.GetAsync(new Uri("/health/live", UriKind.Relative));
        using var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }
}
