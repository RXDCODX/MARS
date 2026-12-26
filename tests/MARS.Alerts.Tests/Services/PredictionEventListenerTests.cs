using System.Text.Json;
using MARS.Alerts.Application.TwitchRewards.Listeners;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Кадры EventSub channel.prediction.* превращаются в события оверлея Prediction
/// без хранения состояния: каждая фаза маппится независимо.
/// </summary>
public class PredictionEventListenerTests
{
    private const string Begin = "channel.prediction.begin";
    private const string Progress = "channel.prediction.progress";
    private const string Lock = "channel.prediction.lock";
    private const string End = "channel.prediction.end";

    [Fact]
    public async Task Begin_IsBroadcastAsActivePrediction()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                Begin,
                """
                {
                  "id": "pred-1",
                  "broadcaster_user_id": "141981764",
                  "broadcaster_user_login": "twitchdev",
                  "broadcaster_user_name": "TwitchDev",
                  "title": "Will the stream last over 4 hours?",
                  "outcomes": [
                    { "id": "out-1", "title": "Yes", "color": "blue" },
                    { "id": "out-2", "title": "No", "color": "pink" }
                  ],
                  "started_at": "2021-05-12T21:10:57.201Z",
                  "locks_at": "2021-05-12T21:15:57.201Z"
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var prediction = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Equal("pred-1", prediction.Id);
        Assert.Equal("Will the stream last over 4 hours?", prediction.Title);
        Assert.Equal("active", prediction.Phase);
        Assert.Equal(
            new DateTimeOffset(2021, 5, 12, 21, 10, 57, 201, TimeSpan.Zero),
            prediction.StartedAt
        );
        Assert.Equal(
            new DateTimeOffset(2021, 5, 12, 21, 15, 57, 201, TimeSpan.Zero),
            prediction.LocksAt
        );
        Assert.Null(prediction.EndedAt);
        Assert.Null(prediction.WinningOutcomeId);
        Assert.Collection(
            prediction.Outcomes,
            outcome =>
            {
                Assert.Equal("out-1", outcome.Id);
                Assert.Equal("Yes", outcome.Title);
                Assert.Equal("blue", outcome.Color);
                Assert.Equal(0, outcome.ChannelPoints);
            },
            outcome =>
            {
                Assert.Equal("out-2", outcome.Id);
                Assert.Equal("No", outcome.Title);
                Assert.Equal("pink", outcome.Color);
                Assert.Equal(0, outcome.ChannelPoints);
            }
        );
    }

    [Fact]
    public async Task Progress_IsBroadcastAsActiveWithChannelPoints()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                Progress,
                """
                {
                  "id": "pred-1",
                  "broadcaster_user_id": "141981764",
                  "title": "Will the stream last over 4 hours?",
                  "outcomes": [
                    {
                      "id": "out-1",
                      "title": "Yes",
                      "color": "blue",
                      "users": 65,
                      "channel_points": 15000,
                      "top_predictors": [
                        { "user_name": "viewer", "channel_points_used": 15000 }
                      ]
                    },
                    {
                      "id": "out-2",
                      "title": "No",
                      "color": "pink",
                      "users": 12,
                      "channel_points": 12000
                    }
                  ],
                  "started_at": "2021-05-12T21:10:57.201Z",
                  "locks_at": "2021-05-12T21:15:57.201Z"
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var prediction = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Equal("active", prediction.Phase);
        Assert.Equal("pred-1", prediction.Id);
        Assert.Equal("Will the stream last over 4 hours?", prediction.Title);
        Assert.NotNull(prediction.StartedAt);
        Assert.NotNull(prediction.LocksAt);
        Assert.Null(prediction.EndedAt);
        Assert.Null(prediction.WinningOutcomeId);
        Assert.Equal(2, prediction.Outcomes.Count);
        Assert.Equal(15000, prediction.Outcomes[0].ChannelPoints);
        Assert.Equal("blue", prediction.Outcomes[0].Color);
        Assert.Equal(12000, prediction.Outcomes[1].ChannelPoints);
        Assert.Equal("pink", prediction.Outcomes[1].Color);
    }

    [Fact]
    public async Task Lock_IsBroadcastAsLockedWithLockedAt()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                Lock,
                """
                {
                  "id": "pred-1",
                  "title": "Will the stream last over 4 hours?",
                  "outcomes": [
                    { "id": "out-1", "title": "Yes", "color": "blue", "users": 65, "channel_points": 15000 },
                    { "id": "out-2", "title": "No", "color": "pink", "users": 12, "channel_points": 12000 }
                  ],
                  "started_at": "2021-05-12T21:10:57.201Z",
                  "locked_at": "2021-05-12T21:15:57.201Z"
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var prediction = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Equal("locked", prediction.Phase);
        Assert.Equal("pred-1", prediction.Id);
        Assert.Equal(
            new DateTimeOffset(2021, 5, 12, 21, 10, 57, 201, TimeSpan.Zero),
            prediction.StartedAt
        );
        Assert.Equal(
            new DateTimeOffset(2021, 5, 12, 21, 15, 57, 201, TimeSpan.Zero),
            prediction.LocksAt
        );
        Assert.Null(prediction.EndedAt);
        Assert.Null(prediction.WinningOutcomeId);
        Assert.Equal(15000, prediction.Outcomes[0].ChannelPoints);
        Assert.Equal(12000, prediction.Outcomes[1].ChannelPoints);
    }

    [Fact]
    public async Task EndResolved_IsBroadcastWithWinnerAndEndedAt()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                End,
                """
                {
                  "id": "pred-1",
                  "title": "Will the stream last over 4 hours?",
                  "winning_outcome_id": "out-2",
                  "outcomes": [
                    { "id": "out-1", "title": "Yes", "color": "blue", "channel_points": 15000 },
                    { "id": "out-2", "title": "No", "color": "pink", "channel_points": 12000 }
                  ],
                  "status": "resolved",
                  "started_at": "2021-05-12T21:10:57.201Z",
                  "ended_at": "2021-05-12T21:20:57.201Z"
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var prediction = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Equal("resolved", prediction.Phase);
        Assert.Equal("pred-1", prediction.Id);
        Assert.Equal("Will the stream last over 4 hours?", prediction.Title);
        Assert.Equal(
            new DateTimeOffset(2021, 5, 12, 21, 10, 57, 201, TimeSpan.Zero),
            prediction.StartedAt
        );
        Assert.Null(prediction.LocksAt);
        Assert.Equal(
            new DateTimeOffset(2021, 5, 12, 21, 20, 57, 201, TimeSpan.Zero),
            prediction.EndedAt
        );
        Assert.Equal("out-2", prediction.WinningOutcomeId);
        Assert.Equal(15000, prediction.Outcomes[0].ChannelPoints);
        Assert.Equal(12000, prediction.Outcomes[1].ChannelPoints);
    }

    [Fact]
    public async Task EndCanceled_IsBroadcastWithNullWinningOutcomeForEmptyId()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                End,
                """
                {
                  "id": "pred-1",
                  "title": "Will the stream last over 4 hours?",
                  "winning_outcome_id": "",
                  "outcomes": [
                    { "id": "out-1", "title": "Yes", "color": "blue", "channel_points": 15000 },
                    { "id": "out-2", "title": "No", "color": "pink" }
                  ],
                  "status": "canceled",
                  "started_at": "2021-05-12T21:10:57.201Z",
                  "ended_at": "2021-05-12T21:20:57.201Z"
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var prediction = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Equal("canceled", prediction.Phase);
        Assert.Null(prediction.WinningOutcomeId);
        Assert.Null(prediction.LocksAt);
        Assert.NotNull(prediction.EndedAt);
        Assert.Equal(15000, prediction.Outcomes[0].ChannelPoints);
        Assert.Equal(0, prediction.Outcomes[1].ChannelPoints);
    }

    [Fact]
    public async Task EndCanceledWithoutWinningOutcomeId_IsNull()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                End,
                """
                {
                  "id": "pred-1",
                  "title": "Will the stream last over 4 hours?",
                  "outcomes": [
                    { "id": "out-1", "title": "Yes", "color": "blue" },
                    { "id": "out-2", "title": "No", "color": "pink" }
                  ],
                  "status": "canceled",
                  "started_at": "2021-05-12T21:10:57.201Z",
                  "ended_at": "2021-05-12T21:20:57.201Z"
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var prediction = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Equal("canceled", prediction.Phase);
        Assert.Null(prediction.WinningOutcomeId);
        Assert.All(prediction.Outcomes, outcome => Assert.Equal(0, outcome.ChannelPoints));
    }

    [Fact]
    public async Task InvalidOrMissingTimestamps_BecomeNullWithoutThrowing()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                Begin,
                """
                {
                  "id": "pred-1",
                  "title": "Broken timestamps",
                  "outcomes": [
                    { "id": "out-1", "title": "Yes", "color": "blue" }
                  ],
                  "started_at": "not-a-timestamp",
                  "locks_at": 12345
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var prediction = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Null(prediction.StartedAt);
        Assert.Null(prediction.LocksAt);
        Assert.Null(prediction.EndedAt);

        sent.Value = null;
        await listener.Handle(
            Notification(
                End,
                """
                {
                  "id": "pred-2",
                  "title": "Broken end timestamp",
                  "winning_outcome_id": null,
                  "outcomes": [
                    { "id": "out-1", "title": "Yes", "color": "blue" }
                  ],
                  "status": "resolved",
                  "ended_at": ""
                }
                """
            ),
            TestContext.Current.CancellationToken
        );

        var ended = Assert.IsType<PredictionEvent>(sent.Value);
        Assert.Null(ended.EndedAt);
        Assert.Null(ended.WinningOutcomeId);
    }

    [Fact]
    public async Task NotificationAndSubscriptionType_MatchCaseInsensitively()
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                "CHANNEL.PREDICTION.BEGIN",
                """
                {
                  "id": "pred-1",
                  "title": "Case insensitive",
                  "outcomes": [{ "id": "out-1", "title": "Yes", "color": "blue" }]
                }
                """,
                messageType: "Notification"
            ),
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(sent.Value);
        Assert.Equal("active", sent.Value!.Phase);
    }

    [Theory]
    [InlineData(Begin, "webhook_callback_verification")]
    [InlineData(End, "revocation")]
    [InlineData("channel.vip.add", "notification")]
    [InlineData("channel.prediction.unknown", "notification")]
    public async Task OtherFrames_AreIgnored(string subscriptionType, string messageType)
    {
        var (overlay, sent) = CreateOverlay();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(
                subscriptionType,
                """{ "id": "pred-1", "outcomes": [{ "id": "out-1", "title": "Yes", "color": "blue" }] }""",
                messageType
            ),
            TestContext.Current.CancellationToken
        );

        Assert.Null(sent.Value);
        overlay.ClientsMock.Verify(
            client => client.Prediction(It.IsAny<PredictionEvent>()),
            Times.Never
        );
    }

    [Fact]
    public async Task NullFrame_IsIgnored()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay);

        await listener.Handle(null!, TestContext.Current.CancellationToken);

        overlay.ClientsMock.Verify(
            client => client.Prediction(It.IsAny<PredictionEvent>()),
            Times.Never
        );
    }

    [Fact]
    public async Task UndefinedRawFrame_IsSkippedWithoutBroadcast()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay);

        await listener.Handle(
            new EventSubRawEvent
            {
                MessageType = "notification",
                SubscriptionType = Begin,
                EventName = Begin,
            },
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            client => client.Prediction(It.IsAny<PredictionEvent>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData(Begin, "[]")]
    [InlineData(Begin, """{"payload":"broken"}""")]
    [InlineData(Begin, """{"payload":{"event":"broken"}}""")]
    [InlineData(
        Begin,
        """{"payload":{"event":{"title":"No id","outcomes":[{"id":"out-1","title":"Yes","color":"blue"}]}}}"""
    )]
    [InlineData(
        Begin,
        """{"payload":{"event":{"id":"","outcomes":[{"id":"out-1","title":"Yes","color":"blue"}]}}}"""
    )]
    [InlineData(Begin, """{"payload":{"event":{"id":"pred-1","title":"No outcomes"}}}""")]
    [InlineData(
        Begin,
        """{"payload":{"event":{"id":"pred-1","title":"Empty outcomes","outcomes":[]}}}"""
    )]
    [InlineData(
        Begin,
        """{"payload":{"event":{"id":"pred-1","title":"Bad outcomes","outcomes":"broken"}}}"""
    )]
    [InlineData(
        Begin,
        """{"payload":{"event":{"id":"pred-1","title":"Bad outcome item","outcomes":["broken"]}}}"""
    )]
    [InlineData(
        Begin,
        """{"payload":{"event":{"id":"pred-1","title":"Outcome without id","outcomes":[{"title":"Yes","color":"blue"}]}}}"""
    )]
    [InlineData(
        End,
        """{"payload":{"event":{"id":"pred-1","title":"Missing status","outcomes":[{"id":"out-1","title":"Yes","color":"blue"}]}}}"""
    )]
    [InlineData(
        End,
        """{"payload":{"event":{"id":"pred-1","title":"Unknown status","status":"active","outcomes":[{"id":"out-1","title":"Yes","color":"blue"}]}}}"""
    )]
    [InlineData(
        End,
        """{"payload":{"event":{"id":"pred-1","title":"Unknown status","status":"finished","outcomes":[{"id":"out-1","title":"Yes","color":"blue"}]}}}"""
    )]
    public async Task MalformedFrames_AreSkippedWithoutBroadcast(
        string subscriptionType,
        string rawJson
    )
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(subscriptionType, rawJson, rawOverride: rawJson),
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            client => client.Prediction(It.IsAny<PredictionEvent>()),
            Times.Never
        );
    }

    private static PredictionEventListener CreateListener(TestOverlayHub overlay) =>
        new(overlay.Context, NullLogger<PredictionEventListener>.Instance);

    private static (TestOverlayHub Overlay, CapturedPrediction Sent) CreateOverlay()
    {
        var overlay = new TestOverlayHub();
        var sent = new CapturedPrediction();
        overlay
            .ClientsMock.Setup(client => client.Prediction(It.IsAny<PredictionEvent>()))
            .Callback<PredictionEvent>(payload => sent.Value = payload)
            .Returns(Task.CompletedTask);
        return (overlay, sent);
    }

    private static EventSubRawEvent Notification(
        string subscriptionType,
        string eventJson,
        string messageType = "notification",
        string? rawOverride = null
    )
    {
        var rawJson =
            rawOverride
            ?? $$"""
                {
                  "metadata": {
                    "message_id": "msg-1",
                    "message_type": "{{messageType}}",
                    "message_timestamp": "2021-05-12T21:10:57.201Z",
                    "subscription_type": "{{subscriptionType}}",
                    "subscription_version": "1"
                  },
                  "payload": {
                    "subscription": {
                      "id": "sub-1",
                      "status": "enabled",
                      "type": "{{subscriptionType}}",
                      "version": "1",
                      "condition": { "broadcaster_user_id": "141981764" },
                      "transport": { "method": "websocket", "session_id": "session-1" },
                      "created_at": "2021-05-12T20:00:00Z",
                      "cost": 0
                    },
                    "event": {{eventJson}}
                  }
                }
                """;

        using var document = JsonDocument.Parse(rawJson);

        return new EventSubRawEvent
        {
            MessageType = messageType,
            SubscriptionType = subscriptionType,
            EventName = subscriptionType,
            Raw = document.RootElement.Clone(),
        };
    }

    private sealed class CapturedPrediction
    {
        public PredictionEvent? Value { get; set; }
    }
}
