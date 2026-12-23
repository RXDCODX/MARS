namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Один ход Эмодзи-рулетки: барабаны, возвраты и событие оверлея.
/// </summary>
public interface IEmojiRouletteTurnProcessor
{
    /// <summary>
    /// Разыгрывает активацию и отправляет одно событие <c>EmojiRoulette</c>.
    /// Возвраты выполняются здесь же, поэтому вызывающий не хранит состояние
    /// хода. false означает, что игра не состоялась (например, каталог эмодзи
    /// недоступен), и кулдаун за неё не начисляется.
    /// </summary>
    Task<bool> ProcessAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Возвращает баллы за активацию, которую очередь не успела разыграть при
    /// остановке хоста. Best-effort: вызывается без токена остановки, команда
    /// ничего не возвращает.
    /// </summary>
    Task RefundDroppedAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    );
}
