using MARS.Shared.Constants.MediaStorage;

namespace MARS.Shared.Constants.MediaStorage;

public static class MemeMediaTranscodePolicyConstants
{
    /// <summary>
    /// Порог, ниже которого видео считается требующим перекода. Публичный,
    /// потому что воркер проверяет им результат: если после перекода битрейт
    /// всё ещё ниже, файл нельзя оставлять в обходе — он перекодировался бы
    /// бесконечно.
    /// </summary>
    public const int MinimumVideoBitrateKbps = 128;

    /// <summary>
    /// Битрейт, который выставляется при перекодировании. Ниже порога
    /// <see cref="MinimumVideoBitrateKbps"/> его опускать нельзя: правило
    /// «битрейт &lt; 128 ⇒ нужен перекод» иначе не станет ложным никогда, и файл
    /// будет перекодироваться бесконечно. Запас в 72 kbps покрывает
    /// округление ffprobe при целочисленном делении.
    /// </summary>
    public const int OutputVideoBitrateKbps = 200;

    /// <summary>Аудио после перекода: MP3 128 kbps, как в монолите.</summary>
    public const int OutputAudioBitrateKbps = 128;
}
