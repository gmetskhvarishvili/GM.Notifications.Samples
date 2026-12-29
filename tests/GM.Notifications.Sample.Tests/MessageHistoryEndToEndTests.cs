using System.Net.Http.Json;
using System.Text.Json;
using GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.EmailNotificationAggregate;
using GM.Notifications.Sample.Domain.BoundedContext.NotificationBoundedContext.SmsNotificationAggregate;
using GM.Notifications.Sample.Domain.SeedWork;
using GM.Notifications.Sample.Persistence.Context;
using GM.Testing.AspNetCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GM.Notifications.Sample.Tests;

/// <summary>What staff see of emails and SMS, against the real database. Requires PostgreSQL; no-ops if it isn't reachable.</summary>
public sealed class MessageHistoryEndToEndTests : IAsyncLifetime
{
    private const string Code = "Your code is 482913";

    private readonly GmWebApplicationFactory<Program> _factory = new GmWebApplicationFactory<Program>().WithEnvironment("Development");
    private readonly string _name = Guid.NewGuid().ToString("N");
    private readonly string _phone = $"+9955{Random.Shared.NextInt64(10_000_000_000, 99_999_999_999)}";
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

    public async Task DisposeAsync()
    {
        if (_infraReady)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Set<EmailNotification>().Where(e => e.To.Contains(_name)).ExecuteDeleteAsync();
            await db.Set<SmsNotification>().Where(e => e.PhoneNumber == _phone).ExecuteDeleteAsync();
        }

        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task TheHistory_SaysWhatHappenedToAMessage_ButNeverItsText()
    {
        if (!_infraReady) return;
        await SeedAsync();

        var emails = await HistoryAsync("emails", $"recipient={_name.ToUpperInvariant()}");
        var smses = await HistoryAsync("smses", $"recipient={Uri.EscapeDataString(_phone)}");

        Assert.Equal(2, emails.Page.TotalCount);
        Assert.Equal([$"b-{_name}@example.com", $"a-{_name}@example.com"], emails.Page.Items.Select(i => i.Recipient));
        Assert.All(emails.Page.Items, i => Assert.Equal("Your one-time code", i.Subject));
        Assert.Equal((_phone, (string?)null), (Assert.Single(smses.Page.Items).Recipient, smses.Page.Items[0].Subject));
        foreach (var json in new[] { emails.Json, smses.Json })
        {
            Assert.DoesNotContain("482913", json, StringComparison.Ordinal);
            Assert.DoesNotContain("\"body\"", json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task TheHistory_IsFilteredAndPaged()
    {
        if (!_infraReady) return;
        await SeedAsync();
        var mine = $"recipient={_name}";

        Assert.Equal(2, (await HistoryAsync("emails", $"{mine}&status=4")).Page.TotalCount);
        Assert.Equal(0, (await HistoryAsync("emails", $"{mine}&status=2")).Page.TotalCount);
        Assert.Equal(0, (await HistoryAsync("emails", $"{mine}&userId={Guid.NewGuid()}")).Page.TotalCount);
        Assert.Equal(2, (await HistoryAsync("emails", $"{mine}&createdFrom={DateTime.UtcNow.AddHours(-1):O}")).Page.TotalCount);
        Assert.Equal(0, (await HistoryAsync("emails", $"{mine}&createdTo={DateTime.UtcNow.AddHours(-1):O}")).Page.TotalCount);

        var second = (await HistoryAsync("emails", $"{mine}&page=2&pageSize=1")).Page;
        Assert.Equal((2, $"a-{_name}@example.com"), (second.TotalCount, Assert.Single(second.Items).Recipient));
    }

    /// <summary>Cancelled, so that a running worker doesn't send them.</summary>
    private async Task SeedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        foreach (var letter in new[] { "a", "b" })
        {
            var email = EmailNotification.Create($"{letter}-{_name}@example.com", "Your one-time code", Code, isHtml: false, maxRetries: 3);
            email.Cancel();
            await unitOfWork.EmailNotificationRepository.AddAsync(email);
            await Task.Delay(5);
        }

        var sms = SmsNotification.Create(_phone, Code, maxRetries: 3);
        sms.Cancel();
        await unitOfWork.SmsNotificationRepository.AddAsync(sms);
        await unitOfWork.SaveChangesAsync();
    }

    private async Task<(string Json, HistoryBody Page)> HistoryAsync(string channel, string query)
    {
        using var client = _factory.CreateClient();
        var json = await client.GetStringAsync(new Uri($"/api/v1/notifications/{channel}/history?{query}", UriKind.Relative));
        return (json, JsonSerializer.Deserialize<HistoryBody>(json, JsonSerializerOptions.Web)!);
    }

    private sealed record HistoryBody(List<MessageBody> Items, int TotalCount);

    private sealed record MessageBody(string Recipient, string? Subject, int Status);
}
