using System.Text.Json;
using MARS.Shared.Contracts.Messaging;
using MARS.TestKit.Hosting;
using MARS.TestKit.RabbitMq;
using Microsoft.AspNetCore.SignalR.Client;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Сквозной путь прогноза: сырой EventSub-кадр из RabbitMQ проходит слушатель
/// MARS.Alerts и доходит до настоящего SignalR-клиента оверлея в camelCase-форме.
/// </summary>
/// <remarks>
/// Подмен нет: PostgreSQL, RabbitMQ, DI, gRPC-порт и хаб настоящие. Кадр
/// публикуется повтором, пока очередь слушателя не начнёт принимать сообщения:
/// иначе первый publish мог бы уйти до привязки очереди при старте хоста.
/// </remarks>
public sealed class PredictionHubIntegrationTests
{
    [Fact]
    public async Task PredictionFrameFromRabbitMqReachesOverlayOverSignalR()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var rabbitMq = await RabbitMqContainerScope.StartAsync(cancellationToken);
        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj",
            usesDatabase: true,
            connectionName: "AlertsDb",
            usesRabbitMq: false,
            extraArguments:
            [
                $"--RabbitMq:Host={rabbitMq.Host}",
                $"--RabbitMq:Port={rabbitMq.Port}",
                $"--RabbitMq:UserName={rabbitMq.UserName}",
                $"--RabbitMq:Password={rabbitMq.Password}",
                "--RabbitMq:VirtualHost=/",
            ],
            cancellationToken: cancellationToken
        );
        await using var publisher = await EventSubRawEventPublisher.StartAsync(
            rabbitMq.Host,
            rabbitMq.Port,
            rabbitMq.UserName,
            rabbitMq.Password,
            cancellationToken
        );

        var received = new TaskCompletionSource<JsonElement>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        await using var overlay = new HubConnectionBuilder()
            .WithUrl(new Uri(scenario.BaseAddress, "hubs/overlay"))
            .Build();
        overlay.On<JsonElement>("Prediction", payload => received.TrySetResult(payload));
        await overlay.StartAsync(cancellationToken);

        var frame = BuildLockFrame();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (!received.Task.IsCompleted && DateTimeOffset.UtcNow < deadline)
        {
            await publisher.PublishAsync(frame, cancellationToken);
            await Task.WhenAny(received.Task, Task.Delay(500, cancellationToken));
        }

        JsonElement payload;
        try
        {
            payload = await received.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        catch (TimeoutException)
        {
            var tail = string.Join(
                Environment.NewLine,
                scenario.Host.Output.Split('\n').TakeLast(120)
            );
            Assert.Fail(
                $"Оверлей не получил Prediction за 30 с. Хвост лога хоста:{Environment.NewLine}{tail}"
            );
            return;
        }

        Assert.Equal("pred-live", payload.GetProperty("id").GetString());
        Assert.Equal("Будет ли стрим дольше 4 часов?", payload.GetProperty("title").GetString());
        Assert.Equal("locked", payload.GetProperty("phase").GetString());
        Assert.Equal(JsonValueKind.String, payload.GetProperty("startedAt").ValueKind);
        Assert.Equal(JsonValueKind.String, payload.GetProperty("locksAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("endedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("winningOutcomeId").ValueKind);

        var outcomes = payload.GetProperty("outcomes");
        Assert.Equal(JsonValueKind.Array, outcomes.ValueKind);
        var outcomeList = outcomes.EnumerateArray().ToArray();
        Assert.Equal(2, outcomeList.Length);
        Assert.Equal("out-1", outcomeList[0].GetProperty("id").GetString());
        Assert.Equal("Да", outcomeList[0].GetProperty("title").GetString());
        Assert.Equal("blue", outcomeList[0].GetProperty("color").GetString());
        Assert.Equal(15000, outcomeList[0].GetProperty("channelPoints").GetInt64());
        Assert.Equal(12000, outcomeList[1].GetProperty("channelPoints").GetInt64());
    }

    private static EventSubRawEvent BuildLockFrame()
    {
        const string rawJson = """
            {
              "metadata": {
                "message_id": "msg-live-1",
                "message_type": "notification",
                "message_timestamp": "2026-01-02T10:05:00Z",
                "subscription_type": "channel.prediction.lock",
                "subscription_version": "1"
              },
              "payload": {
                "subscription": {
                  "id": "sub-live-1",
                  "status": "enabled",
                  "type": "channel.prediction.lock",
                  "version": "1",
                  "condition": { "broadcaster_user_id": "141981764" },
                  "transport": { "method": "websocket", "session_id": "session-live-1" },
                  "created_at": "2026-01-02T09:00:00Z",
                  "cost": 0
                },
                "event": {
                  "id": "pred-live",
                  "broadcaster_user_id": "141981764",
                  "broadcaster_user_login": "twitchdev",
                  "broadcaster_user_name": "TwitchDev",
                  "title": "Будет ли стрим дольше 4 часов?",
                  "outcomes": [
                    { "id": "out-1", "title": "Да", "color": "blue", "users": 65, "channel_points": 15000 },
                    { "id": "out-2", "title": "Нет", "color": "pink", "users": 12, "channel_points": 12000 }
                  ],
                  "started_at": "2026-01-02T10:00:00Z",
                  "locked_at": "2026-01-02T10:05:00Z"
                }
              }
            }
            """;

        using var document = JsonDocument.Parse(rawJson);

        return new EventSubRawEvent
        {
            MessageId = "msg-live-1",
            MessageType = "notification",
            SubscriptionType = "channel.prediction.lock",
            SubscriptionVersion = "1",
            SubscriptionId = "sub-live-1",
            SessionId = "session-live-1",
            EventName = "channel.prediction.lock",
            SourceService = "MARS.Twitch",
            Raw = document.RootElement.Clone(),
        };
    }
}
