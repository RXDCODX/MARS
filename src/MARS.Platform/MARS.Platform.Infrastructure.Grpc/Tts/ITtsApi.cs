using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using MARS.Shared.Contracts.Tts.Control;

namespace MARS.Platform.Infrastructure.Grpc.Tts;

/// <summary>
/// Текущее состояние TTS: включён ли фильтр дубликатов и сколько плееров
/// подключено к хабу.
/// </summary>
public sealed record TtsStatus(bool FilterEnabled, int ConnectedClients);

public interface ITtsApi
{
    Task SetMuteStateAsync(
        bool isMuted,
        double volume,
        CancellationToken cancellationToken = default
    );

    Task SetFilterEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

    Task<bool> ToggleFilterAsync(CancellationToken cancellationToken = default);

    Task ReassignVoiceAsync(string userId, CancellationToken cancellationToken = default);

    Task<double> GetVolumeAsync(CancellationToken cancellationToken = default);

    Task SetVolumeAsync(double volume, CancellationToken cancellationToken = default);

    Task<TtsStatus> GetStatusAsync(CancellationToken cancellationToken = default);
}
