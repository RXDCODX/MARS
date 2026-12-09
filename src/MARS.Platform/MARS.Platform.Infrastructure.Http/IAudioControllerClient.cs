using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.AudioController.Models;

namespace MARS.Platform.Infrastructure.Http;

/// <summary>
/// HTTP-клиент MARS.AudioController — сервиса управления громкостью микрофона
/// и микшером приложений. Работает на Windows-хосте, вне Docker.
/// </summary>
public interface IAudioControllerClient
{
    /// <summary>
    /// Глушит аудиосессии процессов, кроме указанных исключений.
    /// </summary>
    Task<MuteMixerResponse> MuteAsync(
        IReadOnlyList<string>? excludedProcessNames = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Снимает mute со всех сессий, заглушенных этим клиентом.
    /// </summary>
    Task<UnmuteMixerResponse> UnmuteAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Список сессий, которые сейчас заглушены.
    /// </summary>
    Task<MutedSessionsResponse> GetMutedSessionsAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Текущая громкость микрофона.
    /// </summary>
    Task<MicrophoneVolumeResponse> GetMicrophoneVolumeAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Устанавливает громкость микрофона.
    /// </summary>
    Task<MicrophoneVolumeSetResponse> SetMicrophoneVolumeAsync(
        float volume,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Устанавливает громкость микрофона на максимум.
    /// </summary>
    Task<MicrophoneVolumeSetResponse> SetMicrophoneVolumeToMaxAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Базовый адрес сервиса, откуда берутся запросы.
    /// </summary>
    string ServiceEndpoint { get; }

    /// <summary>
    /// Проверяет, что сервис отвечает на <c>/health</c>. Исключения не
    /// пробрасываются: недоступный AudioController — штатный результат
    /// <c>false</c> для панели состояния.
    /// </summary>
    Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default);
}
