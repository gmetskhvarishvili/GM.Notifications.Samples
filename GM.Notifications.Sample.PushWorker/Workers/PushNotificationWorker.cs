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
/// Delivers Pending push rows through Expo in batches, then follows up on Expo's delivery receipts. A token Expo
/// reports as no longer registered (DeviceNotRegistered, at send time or in a receipt) removes the device it belongs
/// to, so nothing is sent to it again; the app registers a fresh token the next time it starts.
/// </summary>
public sealed class PushNotificationWorker(
    ILogger<PushNotificationWorker> logger,
    IServiceScopeFactory scopeFactory,
    NotificationOptions options) : BackgroundService
{
    /// <summary>Expo has most receipts within minutes and keeps them for about a day: this is when to ask.</summary>
    private static readonly TimeSpan ReceiptDelay = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("PushNotificationWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendPendingAsync(stoppingToken);
                await CheckReceiptsAsync(stoppingToken);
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

        // The category doubles as the Android notification channel id, so users can mute a category in OS settings.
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

    private async Task CheckReceiptsAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var sender = scope.ServiceProvider.GetRequiredService<IPushSenderService>();
        var dueBefore = DateTime.UtcNow - ReceiptDelay;

        var sent = await unitOfWork.PushNotificationRepository.FindAsync(
            x => x.Status == NotificationStatus.Sent
                 && x.ProviderMessageId != null
                 && x.ReceiptCheckedAtUtc == null
                 && x.SentAtUtc <= dueBefore,
            false, null, ct);

        var batch = sent.Take(options.WorkerBatchSize).ToList();
        if (batch.Count == 0) return;

        var receipts = (await sender.GetReceiptsAsync(batch.Select(n => n.ProviderMessageId!).ToList(), ct))
            .ToDictionary(r => r.TicketId, StringComparer.Ordinal);

        var deadTokens = new HashSet<string>(StringComparer.Ordinal);
        foreach (var notification in batch)
        {
            var now = DateTime.UtcNow;
            // Checked whether or not Expo had a receipt, so each ticket is asked about once.
            notification.MarkReceiptChecked(now);
            if (!receipts.TryGetValue(notification.ProviderMessageId!, out var receipt) || receipt.Succeeded) continue;

            notification.MarkPermanentlyFailed(receipt.Error ?? "Push delivery failed.", now);
            if (receipt.DeviceNotRegistered) deadTokens.Add(notification.DeviceToken);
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
