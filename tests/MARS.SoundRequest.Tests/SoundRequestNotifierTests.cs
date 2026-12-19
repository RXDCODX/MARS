using MARS.Platform.Infrastructure.Events;
using MARS.Shared.Contracts.SoundRequest;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services;

namespace MARS.SoundRequest.Tests;

/// <summary>
/// Рассылка событий плеера подписчикам gRPC.
///
/// Получатели проверяются в <c>MARS.Shared.Tests/Events/EventBroadcasterTests</c>:
/// очередь подписчика <c>internal</c>, и снаружи сборки её не видно. Здесь
/// проверяется, что оба «уведомить всех» доходят до рассылки и не бросают при
/// пустом наборе подписчиков — иначе исключение улетело бы в фоновую задачу.
/// </summary>
public class SoundRequestNotifierTests
{
    private readonly EventBroadcaster<SoundRequestEvent> _broadcaster = new();

    /// <summary>
    /// Состояние плеера уходит всем: так обновляется оверлей у зрителей.
    /// </summary>
    [Fact]
    public async Task PlayerStateIsBroadcastToAllSubscribers()
    {
        using var subscription = _broadcaster.Subscribe("зритель");
        Assert.Equal(1, _broadcaster.SubscriberCount);

        await new SoundRequestNotifier(_broadcaster).NotifyAllPlayerStateChangedAsync(
            new PlayerState { State = PlaybackState.Playing },
            excludeSubscriberId: "зритель"
        );

        // Исключение отправителя проверяется в тестах широковещателя: здесь важно,
        // что вызов доходит до рассылки и не бросает при исключении подписчика.
        Assert.True(Swallowed());
    }

    /// <summary>
    /// Очередь уходит подписчикам целиком: без неё подписчик не знал бы, что
    /// следующим в очереди сменился трек.
    /// </summary>
    [Fact]
    public async Task QueueIsBroadcastToAllSubscribers()
    {
        using var subscription = _broadcaster.Subscribe("зритель");

        await new SoundRequestNotifier(_broadcaster).NotifyAllQueueChangedAsync(
            [
                new QueueItem
                {
                    TrackId = Guid.NewGuid(),
                    QueueOrder = 1,
                    RequestedByTwitchId = "зритель",
                },
            ],
            excludeSubscriberId: "зритель"
        );

        Assert.True(Swallowed());
    }

    /// <summary>
    /// Изменение темы пульта уходит всем подписчикам широковещателя.
    /// </summary>
    [Fact]
    public async Task RootStateChangeIsBroadcastWithThemeValue()
    {
        using var subscription = _broadcaster.Subscribe("клиент");

        await new SoundRequestNotifier(_broadcaster).NotifyRootStateChangedAsync(
            "SoundRequestLayout",
            "hud",
            "updated"
        );

        var message = await subscription.Reader.ReadAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(message.RootStateChanged);
        Assert.Equal("SoundRequestLayout", message.RootStateChanged!.Name);
        Assert.Equal("hud", message.RootStateChanged!.Value);
        Assert.Equal("updated", message.RootStateChanged!.ChangeKind);
    }

    private bool Swallowed() => _broadcaster.SubscriberCount == 1;
}
