using MARS.Platform.Infrastructure.Events;
using MARS.Shared.Contracts.SoundRequest;
using MARS.SoundRequest;
using MARS.SoundRequest.Application.Mapping;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Application.Services;

/// <summary>
/// Рассылает события плеера подписчикам gRPC-сервиса SoundRequestService.
/// </summary>
public class SoundRequestNotifier(EventBroadcaster<SoundRequestEvent> broadcaster)
{
    /// <summary>
    /// Уведомить клиентов об изменении состояния плеера
    /// </summary>
    /// <param name="playerState">Текущее состояние плеера</param>
    /// <param name="excludeSubscriberId">
    /// ID подписчика, которого нужно исключить из рассылки (например, инициатор изменения)
    /// </param>
    public Task NotifyPlayerStateChangedAsync(
        PlayerState playerState,
        string? excludeSubscriberId = null
    )
    {
        return broadcaster.BroadcastExceptAsync(
            excludeSubscriberId,
            new SoundRequestEvent
            {
                PlayerStateChange = SoundRequestPayloadMapper.ToPayload(playerState),
            }
        );
    }

    /// <summary>
    /// Уведомить клиентов об изменении очереди
    /// </summary>
    /// <param name="queue">Текущая очередь элементов</param>
    /// <param name="excludeSubscriberId">ID подписчика, которого нужно исключить из рассылки</param>
    public Task NotifyQueueChangedAsync(List<QueueItem> queue, string? excludeSubscriberId = null)
    {
        var queueState = new QueueState();
        queueState.Queue.AddRange(SoundRequestPayloadMapper.ToPayload(queue));

        return broadcaster.BroadcastExceptAsync(
            excludeSubscriberId,
            new SoundRequestEvent { QueueChanged = queueState }
        );
    }

    public Task NotifyRootStateChangedAsync(
        string name,
        string value,
        string changeKind,
        string? excludeSubscriberId = null
    )
    {
        return broadcaster.BroadcastExceptAsync(
            excludeSubscriberId,
            new SoundRequestEvent
            {
                RootStateChanged = new RootStateChangedSnapshot
                {
                    Name = name,
                    Value = value,
                    ChangeKind = changeKind,
                },
            }
        );
    }

    /// <summary>
    /// Уведомить всех клиентов (включая не в группе "player")
    /// </summary>
    /// <param name="playerState">Текущее состояние плеера</param>
    /// <param name="excludeSubscriberId">ID подписчика, которого нужно исключить из рассылки</param>
    public Task NotifyAllPlayerStateChangedAsync(
        PlayerState playerState,
        string? excludeSubscriberId = null
    )
    {
        return NotifyPlayerStateChangedAsync(playerState, excludeSubscriberId);
    }

    /// <summary>
    /// Уведомить всех клиентов об изменении очереди
    /// </summary>
    /// <param name="queue">Текущая очередь элементов</param>
    /// <param name="excludeSubscriberId">ID подписчика, которого нужно исключить из рассылки</param>
    public Task NotifyAllQueueChangedAsync(
        List<QueueItem> queue,
        string? excludeSubscriberId = null
    )
    {
        return NotifyQueueChangedAsync(queue, excludeSubscriberId);
    }
}
