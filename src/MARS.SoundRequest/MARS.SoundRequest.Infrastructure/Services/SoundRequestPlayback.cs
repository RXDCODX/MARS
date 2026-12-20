using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Ports;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Infrastructure.Services;

/// <inheritdoc cref="ISoundRequestPlayback" />
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class SoundRequestPlayback(
    StateManager stateManager,
    IPlayerController playerController,
    TrackEventRelay trackEventRelay
) : ISoundRequestPlayback
{
    /// <summary>
    /// Интервал рассылки прогресса. Полоса на пульте доверяет подтверждению не
    /// дольше 0.5 с, поэтому подтверждения должны приходить чаще.
    /// </summary>
    private const long ProgressBroadcastIntervalMs = 400;
    private long _lastProgressBroadcastAtMs = Environment.TickCount64 - ProgressBroadcastIntervalMs;

    public async Task StartedAsync(TrackInfoHubDto track, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await trackEventRelay.OnStartedInvoke(RequireTrack(track));
    }

    public async Task EndedAsync(TrackInfoHubDto track, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await trackEventRelay.OnEndedInvoke(RequireTrack(track));
    }

    public async Task ErrorPlayingAsync(TrackInfoHubDto track, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await trackEventRelay.OnErrorInvoke(RequireTrack(track));
    }

    /// <summary>
    /// Состояние из браузера переносится в состояние сервиса.
    /// </summary>
    /// <remarks>
    /// Прогресс и <see cref="PlayerState.SeekRevision" /> здесь не меняются:
    /// play/pause/volume/video не должны откатывать позицию к устаревшему
    /// снимку клиента. Позицией владеют только <c>TrackProgress</c> и
    /// <c>SeekTrack</c>.
    /// </remarks>
    public async Task FrontStateChangeAsync(
        PlayerStateHubDto state,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (state.State == PlayerStateStateEnum.Playing)
        {
            await playerController.EnsureCurrentQueueItemLoadedAsync();
        }

        await stateManager.UpdateStateAsync(current =>
        {
            current.State = ToDomain(state.State);
            current.IsMuted = state.IsMuted;
            current.Volume = state.Volume;
            current.VideoState = ToDomain(state.VideoState);
        });
    }

    /// <summary>
    /// Фронтенд меняет только громкость. Отдельный путь не трогает остальные поля
    /// снимка и возвращает применённую ревизию для отсечения устаревших echo.
    /// </summary>
    public async Task<VolumeUpdateResult> SetVolumeAsync(
        float volume,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await stateManager.SetVolumeAsync(volume, notify: true);
    }

    public async Task TrackProgressAsync(
        double seconds,
        string? excludeSubscriberId,
        CancellationToken cancellationToken
    )
    {
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastProgressBroadcastAtMs);
        var state = stateManager.GetState();
        // На паузе прогресс приходит один раз как точная позиция остановки;
        // его нельзя терять из-за обычного троттлинга.
        var shouldNotify = false;
        if (state.CurrentQueueItem != null)
        {
            if (state.State == PlaybackState.Paused)
            {
                shouldNotify = true;
                Interlocked.Exchange(ref _lastProgressBroadcastAtMs, now);
            }
            else if (now - last >= ProgressBroadcastIntervalMs)
            {
                shouldNotify =
                    Interlocked.CompareExchange(ref _lastProgressBroadcastAtMs, now, last) == last;
            }
        }

        await stateManager.UpdateCurrentTrackProgressAsync(
            TimeSpan.FromSeconds(Math.Max(0, seconds)),
            notify: shouldNotify,
            excludeSubscriberId
        );
    }

    public async Task SeekAsync(double seconds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await stateManager.SeekTrackAsync(TimeSpan.FromSeconds(Math.Max(0, seconds)), notify: true);
    }

    public async Task SkipAsync(CancellationToken cancellationToken) =>
        await playerController.SkipAsync(cancellationToken);

    public async Task PlayPreviousAsync(CancellationToken cancellationToken) =>
        await playerController.PlayPreviousFromHistoryAsync();

    private static PlaybackState ToDomain(PlayerStateStateEnum state) =>
        state switch
        {
            PlayerStateStateEnum.Playing => PlaybackState.Playing,
            PlayerStateStateEnum.Paused => PlaybackState.Paused,
            PlayerStateStateEnum.SwitchingTrack => PlaybackState.SwitchingTrack,
            PlayerStateStateEnum.WaitingForTrack => PlaybackState.WaitingForTrack,
            _ => PlaybackState.Stopped,
        };

    private static VideoDisplay ToDomain(PlayerStateVideoStateEnum state) =>
        state switch
        {
            PlayerStateVideoStateEnum.NoVideo => VideoDisplay.NoVideo,
            PlayerStateVideoStateEnum.AudioOnly => VideoDisplay.AudioOnly,
            _ => VideoDisplay.Video,
        };

    /// <summary>
    /// Трек обязателен: событие старта, окончания или ошибки некуда адресовать.
    /// </summary>
    /// <remarks>
    /// Проверка перенесена из gRPC-сервиса, где она бросала
    /// <c>RpcException(InvalidArgument)</c>. В хабе такого исключения нет, а
    /// <c>null</c> прошёл бы внутрь и упал бы с <c>NullReferenceException</c>:
    /// клиент получил бы безликое «Failed to invoke», а в лог ушёл бы стектрейс.
    /// </remarks>
    private static BaseTrackInfo RequireTrack(TrackInfoHubDto? track)
    {
        if (track is null)
        {
            throw new ArgumentException("Трек не передан", nameof(track));
        }

        return ToDomain(track);
    }

    private static BaseTrackInfo ToDomain(TrackInfoHubDto track) =>
        new()
        {
            Id = Guid.TryParse(track.Id, out var id) ? id : Guid.Empty,
            TrackName = track.TrackName,
            Authors = track.Authors,
            Duration = ParseDuration(track.Duration),
            // Ссылка у клиента приходит строкой; без неё объект не создаётся
            // вовсе, а трек без адреса всё равно пригоден для события старта и
            // окончания — там важен идентификатор.
            Url = Uri.TryCreate(track.Url, UriKind.Absolute, out var url)
                ? url
                : new Uri("about:blank"),
            ArtworkUrl = Uri.TryCreate(track.ArtworkUrl, UriKind.Absolute, out var artwork)
                ? artwork
                : null,
            VideoId = track.VideoId,
        };

    /// <summary>
    /// Разбирает длительность из строки <c>hh:mm:ss</c>.
    /// </summary>
    /// <remarks>
    /// Неразбираемая строка даёт <see cref="TimeSpan.Zero" />, а не исключение:
    /// иначе один кривой символ в прогрессе трека уронил бы событие окончания
    /// вместе с подписчиками.
    /// </remarks>
    private static TimeSpan ParseDuration(string? value) =>
        TimeSpan.TryParse(value, out var parsed) ? parsed : TimeSpan.Zero;
}
