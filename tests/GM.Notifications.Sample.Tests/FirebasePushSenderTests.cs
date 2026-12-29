using System.Net;
using System.Text;
using System.Text.Json;
using FirebaseAdmin;
using GM.Notifications.Push.Dtos;
using GM.Notifications.Sample.Infrastructure;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GM.Notifications.Sample.Tests;

public sealed class FirebasePushSenderTests
{
    private const string Link = """{"category":"order_updates","url":"https://helpio.ge/orders/1"}""";

    [Fact]
    public async Task Send_GivesTheAppTheTextsAndTheLink()
    {
        var firebase = new FakeFirebase(_ => (HttpStatusCode.OK, """{"name":"projects/test/messages/1"}"""));
        using var sender = SenderTo(firebase);
        var message = Push("token-1") with { ChannelId = "order_updates", Data = Link };

        var result = Assert.Single(await sender.SendAsync([message]));

        Assert.Equal((message.Id, true, "projects/test/messages/1"), (result.MessageId, result.Succeeded, result.TicketId));
        var sent = Assert.Single(firebase.Sent);
        Assert.Equal("token-1", sent.GetProperty("token").GetString());
        Assert.Equal("high", sent.GetProperty("android").GetProperty("priority").GetString());
        var data = sent.GetProperty("data");
        Assert.Equal(("Title", "Text", Link), (data.GetProperty("title").GetString(), data.GetProperty("message").GetString(), data.GetProperty("body").GetString()));
        // The apps have no other channel, and with a notification part a tap would lose the link.
        Assert.Equal("default", data.GetProperty("channelId").GetString());
        Assert.False(sent.TryGetProperty("notification", out _));
    }

    [Fact]
    public async Task Send_TellsDeadTokensFromFailuresWorthRetrying()
    {
        var firebase = new FakeFirebase(token => token switch
        {
            "good" => (HttpStatusCode.OK, """{"name":"projects/test/messages/1"}"""),
            "gone" => (HttpStatusCode.NotFound, Error("NOT_FOUND", "UNREGISTERED")),
            "other-project" => (HttpStatusCode.Forbidden, Error("PERMISSION_DENIED", "SENDER_ID_MISMATCH")),
            _ => (HttpStatusCode.TooManyRequests, Error("RESOURCE_EXHAUSTED", "QUOTA_EXCEEDED")),
        });
        using var sender = SenderTo(firebase);
        PushMessageDto[] messages = [Push("good"), Push("gone"), Push("other-project"), Push("busy")];

        var results = await sender.SendAsync(messages);

        Assert.Equal(messages.Select(m => m.Id), results.Select(r => r.MessageId));
        Assert.Equal([(true, false), (false, true), (false, true), (false, false)], results.Select(r => (r.Succeeded, r.DeviceNotRegistered)));
    }

    [Fact]
    public async Task Send_WithoutAKeyFile_SaysWhatToSet()
    {
        using var sender = new FirebasePushSender(new ConfigurationBuilder().Build());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync([Push("token")]));

        Assert.Contains(FirebasePushSender.ServiceAccountFileKey, error.Message, StringComparison.Ordinal);
    }

    private static PushMessageDto Push(string token) => new(Guid.NewGuid(), token, "Title", "Text");

    private static string Error(string status, string code) =>
        $$$"""{"error":{"status":"{{{status}}}","message":"no","details":[{"@type":"type.googleapis.com/google.firebase.fcm.v1.FcmError","errorCode":"{{{code}}}"}]}}""";

    private static FirebasePushSender SenderTo(FakeFirebase firebase) => new(() => new AppOptions
    {
        Credential = GoogleCredential.FromAccessToken("test"),
        ProjectId = "test",
        HttpClientFactory = firebase,
    });

    /// <summary>Answers by device token and keeps the messages it got.</summary>
    private sealed class FakeFirebase(Func<string, (HttpStatusCode Status, string Body)> answer) : HttpClientFactory
    {
        private readonly List<JsonElement> _sent = [];

        public IReadOnlyList<JsonElement> Sent => _sent;

        private (HttpStatusCode Status, string Body) Answer(string token) => answer(token);

        protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => new Handler(this);

        private sealed class Handler(FakeFirebase firebase) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                var message = document.RootElement.GetProperty("message").Clone();
                lock (firebase._sent) firebase._sent.Add(message);
                var (status, body) = firebase.Answer(message.GetProperty("token").GetString()!);
                return new HttpResponseMessage(status) { RequestMessage = request, Content = new StringContent(body, Encoding.UTF8, "application/json") };
            }
        }
    }
}
