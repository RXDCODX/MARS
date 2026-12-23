namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Один ход Эмодзи-рулетки: барабаны, возвраты и событие оверлея.
/// </summary>
public interface IEmojiRouletteTurnProcessor
{
    /// <summary>
    /// Разыгрывает активацию и отправляет одно событие <c>EmojiRoulette</c>.
    /// Возвраты выполняются здесь же, поэтому вызывающий не хранит состояние хода.
    /// </summary>
    Task ProcessAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    );
}
