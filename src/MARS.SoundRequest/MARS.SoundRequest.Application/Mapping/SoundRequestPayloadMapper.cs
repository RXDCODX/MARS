using MARS.Shared.Contracts.SoundRequest;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Domain.Entities;
using ProtoPlaybackState = MARS.Shared.Contracts.SoundRequest.SoundRequestPlaybackState;
using ProtoPlayerState = MARS.Shared.Contracts.SoundRequest.PlayerStateSnapshot;
using ProtoQueueItem = MARS.Shared.Contracts.SoundRequest.QueueItemSnapshot;
using ProtoTrackInfo = MARS.Shared.Contracts.SoundRequest.TrackInfo;
using ProtoVideoDisplay = MARS.Shared.Contracts.SoundRequest.SoundRequestVideoDisplay;

namespace MARS.SoundRequest.Application.Mapping;

/// <summary>
/// Перевод доменных сущностей очереди звуковых запросов в proto.
/// </summary>
/// <remarks>
/// <para>
/// Только в одну сторону: обратное преобразование живёт в
/// <c>SoundRequestHubMapper</c> и отдаёт форму хаба, потому что именно её ждёт
/// браузер. Держать тут ещё и <c>ToDto</c> было бессмысленно — после переноса
/// команд клиента в <c>ISoundRequestPlayback</c> обратный путь по proto больше
/// не используется никем, то есть это были бы пять непокрытых методов без
/// единого вызова.
/// </para>
/// </remarks>
public static class SoundRequestPayloadMapper
{
    public static ProtoPlayerState ToPayload(PlayerState state)
    {
        return new ProtoPlayerState
        {
            Id = state.Id.ToString(),
            CurrentQueueItemId = state.CurrentQueueItemId?.ToString() ?? string.Empty,
            HasCurrentTrackProgress = state.CurrentTrackProgress.HasValue,
            CurrentTrackProgressSeconds = (long)(state.CurrentTrackProgress?.TotalSeconds ?? 0),
            CurrentTrackProgressMilliseconds = (long)(
                state.CurrentTrackProgress?.TotalMilliseconds ?? 0
            ),
            SeekRevision = state.SeekRevision,
            VolumeRevision = state.VolumeRevision,
            State = ToPayload(state.State),
            VideoState = ToPayload(state.VideoState),
            IsMuted = state.IsMuted,
            PausedByMute = state.PausedByMute,
            Volume = state.Volume,
            CurrentQueueItem = ToPayload(state.CurrentQueueItem),
            BrowserTrack = ToBrowserTrackPayload(state.BrowserTrack),
        };
    }

    public static BrowserTrackSnapshot? ToBrowserTrackPayload(BrowserTrackInfo? track)
    {
        if (track is null)
        {
            return null;
        }

        return new BrowserTrackSnapshot
        {
            Source = track.Source,
            Title = track.Title,
            Artist = track.Artist,
            Album = track.Album,
            ArtworkUrl = track.ArtworkUrl,
            Url = track.Url,
            DurationSeconds = track.DurationSeconds,
            PositionSeconds = track.PositionSeconds,
            ReportedAtUtc = track.ReportedAtUtc,
        };
    }

    public static List<ProtoQueueItem> ToPayload(List<QueueItem> queue)
    {
        return [.. queue.Select(item => ToPayload(item)!)];
    }

    /// <summary>
    /// Элемент очереди остаётся <c>null</c>, если его нет: пустой
    /// <c>QueueItemSnapshot</c> клиент рисует как трек без названия.
    /// </summary>
    public static ProtoQueueItem? ToPayload(QueueItem? item)
    {
        if (item is null)
        {
            return null;
        }

        return new ProtoQueueItem
        {
            Id = item.Id.ToString(),
            TrackId = item.TrackId.ToString(),
            Track = ToPayload(item.Track),
            QueueOrder = item.QueueOrder,
            RequestedByTwitchId = item.RequestedByTwitchId,
            RequestedByDisplayName = item.RequestedByDisplayName,
            RequestedAt = item.RequestedAt.ToString("O"),
        };
    }

    /// <summary>
    /// Трек остаётся <c>null</c>, если его нет, иначе клиент получает пустой
    /// <c>TrackInfo</c> с нулевой длительностью и «неизвестным исполнителем».
    /// </summary>
    public static ProtoTrackInfo? ToPayload(BaseTrackInfo? track)
    {
        if (track is null)
        {
            return null;
        }

        var info = new ProtoTrackInfo
        {
            Id = track.Id.ToString(),
            TrackName = track.TrackName,
            DurationSeconds = (long)track.Duration.TotalSeconds,
            Url = track.Url.ToString(),
            LastTimePlays = track.LastTimePlays.ToString("O"),
            ArtworkUrl = track.ArtworkUrl?.ToString() ?? string.Empty,
            VideoId = track.VideoId ?? string.Empty,
            MediaUrl = track.MediaUrl ?? string.Empty,
            MediaKind = track.MediaKind ?? string.Empty,
            CacheStatus = track.CacheStatus,
            IsDeleted = track.IsDeleted,
            CreatedAt = track.CreatedAt.ToString("O"),
            UpdatedAt = track.UpdatedAt.ToString("O"),
        };

        info.Authors.AddRange(track.Authors ?? []);

        return info;
    }

    public static ProtoPlaybackState ToPayload(PlaybackState state)
    {
        return state switch
        {
            PlaybackState.Playing => ProtoPlaybackState.Playing,
            PlaybackState.Paused => ProtoPlaybackState.Paused,
            PlaybackState.SwitchingTrack => ProtoPlaybackState.SwitchingTrack,
            PlaybackState.WaitingForTrack => ProtoPlaybackState.WaitingForTrack,
            _ => ProtoPlaybackState.Stopped,
        };
    }

    public static ProtoVideoDisplay ToPayload(VideoDisplay display)
    {
        return display switch
        {
            VideoDisplay.NoVideo => ProtoVideoDisplay.NoVideo,
            VideoDisplay.AudioOnly => ProtoVideoDisplay.AudioOnly,
            _ => ProtoVideoDisplay.Video,
        };
    }
}
