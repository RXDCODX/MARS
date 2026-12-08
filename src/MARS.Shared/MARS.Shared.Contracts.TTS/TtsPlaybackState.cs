namespace MARS.Shared.Contracts.TTS;

/// <summary>
/// Текущее состояние общего плеера TTS.
/// </summary>
/// <remarks>
/// FROM MARS.TTS =&gt; TO listeners. Слушатель запрашивает состояние при
/// подключении: широковещательные <c>TtsStopped</c>/<c>TtsStateChanged</c>
/// он мог пропустить, а общий mute должен действовать и на него.
/// </remarks>
public sealed class TtsPlaybackState
{
    /// <summary>Плеер заглушён: воспроизводить ничего не нужно.</summary>
    public bool IsStopped { get; set; }

    /// <summary>Громкость в диапазоне 0..2.</summary>
    public double Volume { get; set; }
}
