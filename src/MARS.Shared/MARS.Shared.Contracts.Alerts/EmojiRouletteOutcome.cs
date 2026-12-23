namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Итог прокрутки эмодзи-рулетки.
/// </summary>
public enum EmojiRouletteOutcome
{
    /// <summary>Барабаны не совпали — ничего не возвращается.</summary>
    Miss,

    /// <summary>Три одинаковых эмодзи — возвращается стоимость активации.</summary>
    SameEmoji,

    /// <summary>Три эмодзи семейства Kappa — джекпот: возвращаются все ожидающие редемпшены зрителя.</summary>
    Jackpot,
}
