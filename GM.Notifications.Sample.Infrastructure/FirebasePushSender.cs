using System.Text.Json;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using GM.Notifications.Push.Abstractions;
using GM.Notifications.Push.Dtos;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Configuration;

namespace GM.Notifications.Sample.Infrastructure;

/// <summary>
/// Sends push notifications straight through Firebase Cloud Messaging, in place of the library's Expo sender. Device
/// tokens are Firebase registration tokens. Firebase says at once whether it took a message, so there are no receipts.
/// </summary>
public sealed class FirebasePushSender : IPushSenderService, IDisposable
{
    public const string ServiceAccountFileKey = "Push:ServiceAccountFile";

    /// <summary>The one channel the apps create on Android; users choose what they get in the apps' own settings.</summary>
    private const string AndroidChannelId = "default";

    /// <summary>Firebase takes at most this many messages at a time.</summary>
    private const int BatchSize = 500;

    /// <summary>A phone that was off longer than this doesn't get the notification; it stays in the app's list.</summary>
    private static readonly TimeSpan TimeToLive = TimeSpan.FromDays(1);

    private readonly Lazy<FirebaseApp> _app;

    /// <summary>
    /// Reads the service account's private key from the file named in <see cref="ServiceAccountFileKey"/>: a full path, or a
    /// file next to the app.
    /// </summary>
    public FirebasePushSender(IConfiguration configuration) : this(() => OptionsFrom(configuration))
    {
    }

    /// <summary>The options are read on first use: only the push worker sends, the other processes need no key.</summary>
    public FirebasePushSender(Func<AppOptions> options) =>
        // Named, as Firebase keeps its apps in one process-wide list.
        _app = new Lazy<FirebaseApp>(() => FirebaseApp.Create(options(), $"push-{Guid.NewGuid():N}"), LazyThreadSafetyMode.PublicationOnly);

    public async Task<IReadOnlyList<PushSendResult>> SendAsync(
        IReadOnlyList<PushMessageDto> messages, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var messaging = FirebaseMessaging.GetMessaging(_app.Value);
        var results = new List<PushSendResult>(messages.Count);

        foreach (var batch in messages.Chunk(BatchSize))
        {
            var response = await messaging.SendEachAsync(batch.Select(ToFirebase), cancellationToken);
            results.AddRange(batch.Zip(response.Responses, ToResult));
        }

        return results;
    }

    public Task<IReadOnlyList<PushReceipt>> GetReceiptsAsync(
        IReadOnlyCollection<string> ticketIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PushReceipt>>([]);

    public void Dispose()
    {
        if (_app.IsValueCreated) _app.Value.Delete();
    }

    /// <summary>
    /// Data only, in the shape expo-notifications draws itself, also while the app is closed: <c>body</c> is the JSON the
    /// app gets as the notification's data. With Firebase's own notification part, a tap would lose the link.
    /// </summary>
    private static Message ToFirebase(PushMessageDto message)
    {
        var data = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = message.Title,
            ["message"] = message.Body,
            ["channelId"] = AndroidChannelId,
        };
        if (!string.IsNullOrWhiteSpace(message.Data)) data["body"] = message.Data;

        return new Message
        {
#pragma warning disable CS0618 // Firebase is moving to installation ids; expo-notifications still gives a token, and this field takes both.
            Token = message.DeviceToken,
#pragma warning restore CS0618
            Data = data,
            // High: shown right away, also on a phone that is asleep.
            Android = new AndroidConfig { Priority = Priority.High, TimeToLive = TimeToLive },
        };
    }

    private static PushSendResult ToResult(PushMessageDto message, SendResponse response)
    {
        if (response.IsSuccess) return new PushSendResult(message.Id, true, response.MessageId);

        var code = response.Exception.MessagingErrorCode;
        return new PushSendResult(
            message.Id,
            false,
            Error: $"{code?.ToString() ?? response.Exception.ErrorCode.ToString()}: {response.Exception.Message}",
            // Uninstalled or renewed, or from an app of another Firebase project: it will never work.
            DeviceNotRegistered: code is MessagingErrorCode.Unregistered or MessagingErrorCode.SenderIdMismatch);
    }

    private static AppOptions OptionsFrom(IConfiguration configuration)
    {
        var file = configuration[ServiceAccountFileKey];
        if (string.IsNullOrWhiteSpace(file))
        {
            throw new InvalidOperationException(
                $"{ServiceAccountFileKey} is empty: set it in {SecretsFile.Name} to the path of the Firebase service account's key file.");
        }

        return new AppOptions { Credential = CredentialFactory.FromFile<ServiceAccountCredential>(Path.GetFullPath(file, AppContext.BaseDirectory)).ToGoogleCredential() };
    }
}
