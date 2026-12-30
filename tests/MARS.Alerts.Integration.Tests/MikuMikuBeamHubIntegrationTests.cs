using System.Text.Json;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Messaging;
using MARS.TestKit.Hosting;
using MARS.TestKit.RabbitMq;
using Microsoft.AspNetCore.SignalR.Client;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Сквозной путь MIKU MIKU BEAM: сообщение чата и погашение награды из RabbitMQ
/// проходят реальный хост MARS.Alerts и доходят до SignalR-клиента оверлея
/// событием <c>MikuMikuBeam</c> с участниками в camelCase.
/// </summary>
/// <remarks>
/// Подмен нет: PostgreSQL, RabbitMQ, DI и хаб настоящие. Сообщение чата
/// публикуется повтором, пока оверлей не получит <c>NewMessage</c> (это
/// подтверждает, что очередь слушателя уже принимает сообщения), затем даётся
/// пауза на обработку соседней очередей <c>ChatUserListener</c>, и только после
/// этого публикуется погашение награды.
/// </remarks>
public sealed class MikuMikuBeamHubIntegrationTests
{
    private const string ParticipantId = "42";
    private const string ParticipantName = "miku-beamer";
    private const string ParticipantColor = "#123456";

    [Fact]
    public async Task ChatAndRewardFromRabbitMqReachOverlayAsMikuMikuBeamWithUsers()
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
        await using var publisher = await MikuMikuBeamEventPublisher.StartAsync(
            rabbitMq.Host,
            rabbitMq.Port,
            rabbitMq.UserName,
            rabbitMq.Password,
            cancellationToken
        );

        var chatReceived = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var beamReceived = new TaskCompletionSource<JsonElement>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        await using var overlay = new HubConnectionBuilder()
            .WithUrl(new Uri(scenario.BaseAddress, "hubs/overlay"))
            .Build();
        overlay.On<JsonElement>("NewMessage", _ => chatReceived.TrySetResult());
        overlay.On<JsonElement>("MikuMikuBeam", payload => beamReceived.TrySetResult(payload));
        await overlay.StartAsync(cancellationToken);

        var chatMessage = new ChatEventMessageEvent
        {
            Id = "chat-live-1",
            UserId = ParticipantId,
            UserName = ParticipantName,
            DisplayName = "Miku Beamer",
            Message = "beam",
            ChatColor = ParticipantColor,
        };
        var chatDeadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (!chatReceived.Task.IsCompleted && DateTimeOffset.UtcNow < chatDeadline)
        {
            await publisher.PublishChatAsync(chatMessage, cancellationToken);
            await Task.WhenAny(chatReceived.Task, Task.Delay(500, cancellationToken));
        }

        if (!chatReceived.Task.IsCompleted)
        {
            Assert.Fail(
                $"Оверлей не получил NewMessage за 30 с. Хвост лога хоста:{Environment.NewLine}{HostLogTail(scenario)}"
            );
        }

        // ChatUserListener читает собственную очередь, поэтому NewMessage
        // доказывает только готовность шины и соседнего слушателя.
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

        var rewardEvent = new RewardRedeemedEvent
        {
            RewardId = "reward-live-1580",
            RewardTitle = "MIKU MIKU BEAM",
            Cost = 1580,
            UserId = ParticipantId,
            UserName = ParticipantName,
            BroadcasterUserId = TwitchConstants.ChannelId,
            IsFollower = true,
        };
        var beamDeadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (!beamReceived.Task.IsCompleted && DateTimeOffset.UtcNow < beamDeadline)
        {
            await publisher.PublishRewardAsync(rewardEvent, cancellationToken);
            await Task.WhenAny(beamReceived.Task, Task.Delay(500, cancellationToken));
        }

        JsonElement payload;
        try
        {
            payload = await beamReceived.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        catch (TimeoutException)
        {
            Assert.Fail(
                $"Оверлей не получил MikuMikuBeam за 30 с. Хвост лога хоста:{Environment.NewLine}{HostLogTail(scenario)}"
            );
            return;
        }

        Assert.False(payload.TryGetProperty("usersJson", out _));
        var users = payload.GetProperty("users");
        Assert.Equal(JsonValueKind.Array, users.ValueKind);
        var participant = Assert.Single(users.EnumerateArray());
        Assert.Equal(ParticipantId, participant.GetProperty("twitchId").GetString());
        Assert.Equal(ParticipantColor, participant.GetProperty("chatColor").GetString());
    }

    private static string HostLogTail(ServiceHostScenario scenario) =>
        string.Join(Environment.NewLine, scenario.Host.Output.Split('\n').TakeLast(120));
}
