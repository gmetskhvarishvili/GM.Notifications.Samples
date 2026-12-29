using GM.Notifications.Domain.Enums;
using GM.Notifications.Options;
using GM.Notifications.Push.Abstractions;
using GM.Notifications.Push.Dtos;
using GM.Notifications.Sample.Domain.SeedWork;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GM.Notifications.Sample.PushWorker.Workers;

/// <summary>
/// Delivers Pending push rows through Firebase in batches. A token Firebase reports as no longer registered removes the
/// device it belongs to, so nothing is sent to it again; the app registers a fresh token the next time it starts.
/// </summary>
public sealed class PushNotificationWorker(
    ILogger<PushNotificationWorker> logger,
    IServiceScopeFactory scopeFactory,
    NotificationOptions options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("PushNotificationWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { logger.LogError(ex, "Unhandled error in PushNotificationWorker."); }

            await Task.Delay(TimeSpan.FromSeconds(options.WorkerIntervalSeconds), stoppingToken);
        }
    }

    private async Task SendPendingAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var sender = scope.ServiceProvider.GetRequiredService<IPushSenderService>();
        var nowUtc = DateTime.UtcNow;

        var pending = await unitOfWork.PushNotificationRepository.FindAsync(
            x => x.Status == NotificationStatus.Pending
                 && x.RetryCount < x.MaxRetries
                 && (x.ScheduledAtUtc == null || x.ScheduledAtUtc <= nowUtc),
            false, null, ct);

        var batch = pending.Take(options.WorkerBatchSize).ToList();
        if (batch.Count == 0) return;

        logger.LogInformation("Processing {Count} pending push notifications.", batch.Count);

        var messages = batch.Select(n => new PushMessageDto(
            n.Id, n.DeviceToken, n.Title, n.Body, n.Category, n.Data, n.CorrelationId)).ToList();

        IReadOnlyList<PushSendResult> results;
        try
        {
            results = await sender.SendAsync(messages, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending {Count} push notifications failed; they will be retried.", batch.Count);
            foreach (var notification in batch) notification.MarkFailed(ex.Message, DateTime.UtcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        var byId = results.ToDictionary(r => r.MessageId);
        var deadTokens = new HashSet<string>(StringComparer.Ordinal);
        foreach (var notification in batch)
        {
            var now = DateTime.UtcNow;
            if (!byId.TryGetValue(notification.Id, out var result))
            {
                notification.MarkFailed("No result from the push provider.", now);
            }
            else if (result.Succeeded)
            {
                notification.MarkSent(now, result.TicketId);
            }
            else if (result.DeviceNotRegistered)
            {
                notification.MarkPermanentlyFailed(result.Error ?? "DeviceNotRegistered", now);
                deadTokens.Add(notification.DeviceToken);
            }
            else
            {
                logger.LogWarning("Push notification {Id} failed: {Error}", notification.Id, result.Error);
                notification.MarkFailed(result.Error ?? "Push send failed.", now);
            }
        }

        await RemoveDevicesAsync(unitOfWork, deadTokens, ct);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task RemoveDevicesAsync(IUnitOfWork unitOfWork, HashSet<string> deadTokens, CancellationToken ct)
    {
        if (deadTokens.Count == 0) return;

        var devices = await unitOfWork.UserDeviceRepository.FindAsync(
            d => d.PushToken != null && deadTokens.Contains(d.PushToken), false, null, ct);
        unitOfWork.UserDeviceRepository.RemoveRange(devices);
        logger.LogInformation("Removed {Count} devices whose push token is no longer registered.", devices.Count);
    }
}
