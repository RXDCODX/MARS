using MARS.Twitch.Models;

namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Эмодзи-рулетка: три барабана, итог и возвраты. Направление: MARS.Alerts → MARS.ClientUi.
/// </summary>
public class EmojiRouletteEvent : OverlayEventAbstract
{
    /// <summary>Зритель, активировавший игру.</summary>
    public TwitchUserDto? User { get; set; }

    /// <summary>Выпавшие эмодзи по барабанам.</summary>
    public List<EmojiRouletteSlot> Slots { get; set; } = [];

    /// <summary>Итог прокрутки.</summary>
    public EmojiRouletteOutcome Outcome { get; set; }

    /// <summary>Сколько баллов вернулось зрителю.</summary>
    public int RefundedPoints { get; set; }

    /// <summary>Сколько ожидающих редемпшенов канала вернулось при джекпоте.</summary>
    public int RefundedRedemptions { get; set; }
}
