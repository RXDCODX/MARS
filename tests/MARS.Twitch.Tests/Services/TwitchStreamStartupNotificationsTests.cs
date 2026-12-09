using MARS.Platform.Infrastructure.Http;
using MARS.Twitch.Infrastructure.Services.StreamBotNotifications;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Client.Interfaces;
using TwitchLib.Client.Models;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Уведомления в чат при старте стрима.
///
/// Проверяется главное: если аудиоконтроллер не поднялся, зрители получают
/// напоминание. Без него звуковые запросы просто не работали бы, и никто бы
/// не понял почему.
/// </summary>
public class TwitchStreamStartupNotificationsTests
{
    [Fact]
    public async Task MissingAudioControllerIsReportedToChat()
    {
        var client = ConnectedClient();
        var notifications = Create(client.Object, health: false);

        await InvokeAsync(notifications, "PubSubOnlineOnStreamUp");

        client.Verify(
            instance =>
                instance.SendMessageAsync(It.IsAny<JoinedChannel>(), It.IsAny<string>(), default),
            Times.AtLeastOnce
        );
    }

    /// <summary>
    /// Здоровый аудиоконтроллер не порождает сообщений: при каждом старте стрима
    /// в чат улетало бы напоминание обратно.
    /// </summary>
    [Fact]
    public async Task HealthyAudioControllerStaysQuiet()
    {
        var client = ConnectedClient();
        var notifications = Create(client.Object, health: true);

        await InvokeAsync(notifications, "PubSubOnlineOnStreamUp");

        client.Verify(
            instance =>
                instance.SendMessageAsync(It.IsAny<JoinedChannel>(), It.IsAny<string>(), default),
            Times.Never
        );
    }

    [Fact]
    public async Task OfflineStreamIsAnnounced()
    {
        var client = ConnectedClient();
        var notifications = Create(client.Object, health: true);

        await InvokeAsync(notifications, "PubSibOfflineStream");

        client.Verify(
            instance =>
                instance.SendMessageAsync(It.IsAny<JoinedChannel>(), It.IsAny<string>(), default),
            Times.Once
        );
    }

    /// <summary>
    /// Проверка идёт через общий клиент AudioController: адрес и таймаут живут
    /// в его регистрации, а не в копии URL внутри уведомлений.
    /// </summary>
    [Fact]
    public async Task HealthCheckUsesAudioControllerClient()
    {
        var audioController = new Mock<IAudioControllerClient>();
        audioController
            .Setup(instance => instance.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var notifications = Create(Mock.Of<ITwitchClient>(), audioController.Object);

        await InvokeAsync(notifications, "PubSubOnlineOnStreamUp");

        audioController.Verify(
            instance => instance.CheckHealthAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task StartAndStopAreNoOps()
    {
        var notifications = Create(Mock.Of<ITwitchClient>(), health: true);

        await notifications.StartAsync(TestContext.Current.CancellationToken);
        await notifications.StopAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Обработчики событий внутренние и подписаны на EventSub, поэтому вызываются
    /// напрямую — так же, как их зовёт Twitch.
    /// </summary>
    private static Task InvokeAsync(TwitchStreamStartupNotifications notifications, string handler)
    {
        var method = typeof(TwitchStreamStartupNotifications).GetMethod(
            handler,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;

        return (Task)method.Invoke(notifications, [null, null])!;
    }

    /// <summary>
    /// Канал должен быть «подключён»: расширение отправки читает список
    /// подключённых каналов и сам ищет канал через GetJoinedChannel, а без обоих
    /// ответов оно молча уходит, не отправив ничего.
    /// </summary>
    private static Mock<ITwitchClient> ConnectedClient()
    {
        var client = new Mock<ITwitchClient>();
        client
            .SetupGet(instance => instance.JoinedChannels)
            .Returns([
                new JoinedChannel(MARS.Twitch.Infrastructure.Extensions.TwitchConstants.Channel),
            ]);
        client
            .Setup(instance => instance.GetJoinedChannel(It.IsAny<string>()))
            .Returns(
                new JoinedChannel(MARS.Twitch.Infrastructure.Extensions.TwitchConstants.Channel)
            );
        client
            .Setup(instance =>
                instance.SendMessageAsync(It.IsAny<JoinedChannel>(), It.IsAny<string>(), default)
            )
            .Returns(Task.CompletedTask);

        return client;
    }

    private static TwitchStreamStartupNotifications Create(ITwitchClient client, bool health) =>
        Create(client, AudioController(health));

    private static TwitchStreamStartupNotifications Create(
        ITwitchClient client,
        IAudioControllerClient audioController
    ) =>
        new(
            NullLogger<TwitchStreamStartupNotifications>.Instance,
            client,
            new TestLifetime(),
            OfflineEventSub.Create(),
            audioController
        );

    private static IAudioControllerClient AudioController(bool health)
    {
        var client = new Mock<IAudioControllerClient>();
        client
            .Setup(instance => instance.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(health);

        return client.Object;
    }
}
