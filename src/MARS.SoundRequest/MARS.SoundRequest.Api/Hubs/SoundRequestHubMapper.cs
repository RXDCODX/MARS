using MARS.Shared.Contracts.SoundRequest;
using MARS.SoundRequest.Application.Models;
using ProtoPlaybackState = MARS.Shared.Contracts.SoundRequest.SoundRequestPlaybackState;
using ProtoVideoDisplay = MARS.Shared.Contracts.SoundRequest.SoundRequestVideoDisplay;

namespace MARS.SoundRequest.Api.Hubs;

/// <summary>
/// Перевод между снимками из proto и формой хаба.
/// </summary>
/// <remarks>
/// <para>
/// Нужен потому, что одна команда клиента приходит двумя транспортами в двух
/// формах: gRPC-сервис получает снимок из proto, хаб — объект
/// <c>PlayerStateHubDto</c>, каким его шлёт браузер.
/// </para>
/// <para>
/// Перечисления сопоставляются поимени, а не по номеру: значение на проводе
/// приходит строкой, и молчаливое сравнение с числом дало бы состояние не
/// «играет».
/// </para>
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class SoundRequestHubMapper
{
    /// <summary>Состояние из proto в форму хаба.</summary>
    public static PlayerStateHubDto ToHubState(PlayerStateSnapshot state) =>
        new()
        {
            Id = state.Id,
            CurrentQueueItemId = string.IsNullOrEmpty(state.CurrentQueueItemId)
                ? null
                : state.CurrentQueueItemId,
            // В proto прогресс в целых секундах, а браузер ждёт строку hh:mm:ss.
            // Без разбора TimeSpan на часы клиент получал бы 0 и начинал трек
            // с нуля. Миллисекунды сохраняют плавность полосы между секундами.
            CurrentTrackProgress = state.HasCurrentTrackProgress
                ? TimeSpan
                    .FromMilliseconds(
                        state.CurrentTrackProgressMilliseconds != 0
                            ? state.CurrentTrackProgressMilliseconds
                            : state.CurrentTrackProgressSeconds * 1000
                    )
                    .ToString()
                : null,
            SeekRevision = state.SeekRevision,
            VolumeRevision = state.VolumeRevision,
            State = ToHubState(state.State),
            VideoState = ToHubState(state.VideoState),
            IsMuted = state.IsMuted,
            PausedByMute = state.PausedByMute,
            Volume = (float)state.Volume,
            CurrentQueueItem = state.CurrentQueueItem is null
                ? null
                : new QueueItemHubDto
                {
                    Id = state.CurrentQueueItem.Id,
                    Track = ToHubTrack(state.CurrentQueueItem.Track),
                    RequestedByTwitchId = state.CurrentQueueItem.RequestedByTwitchId,
                    RequestedByDisplayName = state.CurrentQueueItem.RequestedByDisplayName,
                    RequestedAt = state.CurrentQueueItem.RequestedAt,
                },
            BrowserTrack = ToHubBrowserTrack(state.BrowserTrack),
        };

    private static BrowserTrackSnapshot? ToHubBrowserTrack(BrowserTrackSnapshot? track) =>
        track is null
            ? null
            : new BrowserTrackSnapshot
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

    /// <summary>Трек из proto в форму хаба.</summary>
    public static TrackInfoHubDto? ToHubTrack(TrackInfo? track) =>
        track is null
            ? null
            : new TrackInfoHubDto
            {
                Id = track.Id,
                TrackName = track.TrackName,
                Authors = [.. track.Authors],
                // В proto длительность в целых секундах, а браузер ждёт hh:mm:ss.
                Duration = TimeSpan.FromSeconds(track.DurationSeconds).ToString(),
                Url = track.Url,
                ArtworkUrl = track.ArtworkUrl,
                VideoId = track.VideoId,
                MediaUrl = track.MediaUrl,
                MediaKind = track.MediaKind,
                CacheStatus = track.CacheStatus,
            };

    /// <summary>Состояние воспроизведения.</summary>
    /// <remarks>
    /// Отображение полное, без схлопывания: все пять значений proto есть и в
    /// домене, и в форме хаба. Раньше «всё, кроме Playing и Paused» превращалось
    /// в <c>Stopped</c>, и состояние <c>WaitingForTrack</c>, которое
    /// <c>StateManager</c> ставит при каждом переключении трека, доезжало бы до
    /// клиента как «остановлено».
    /// </remarks>
    public static PlayerStateStateEnum ToHubState(ProtoPlaybackState state) =>
        state switch
        {
            ProtoPlaybackState.Playing => PlayerStateStateEnum.Playing,
            ProtoPlaybackState.Paused => PlayerStateStateEnum.Paused,
            ProtoPlaybackState.SwitchingTrack => PlayerStateStateEnum.SwitchingTrack,
            ProtoPlaybackState.WaitingForTrack => PlayerStateStateEnum.WaitingForTrack,
            _ => PlayerStateStateEnum.Stopped,
        };

    /// <summary>Режим видео.</summary>
    public static PlayerStateVideoStateEnum ToHubState(ProtoVideoDisplay state) =>
        state switch
        {
            ProtoVideoDisplay.NoVideo => PlayerStateVideoStateEnum.NoVideo,
            ProtoVideoDisplay.AudioOnly => PlayerStateVideoStateEnum.AudioOnly,
            _ => PlayerStateVideoStateEnum.Video,
        };
}
