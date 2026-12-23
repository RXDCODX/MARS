using System.Threading.Channels;
using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Заглушка хода рулетки: складывает сыгранные активации в канал и умеет
/// держать ход открытым, чтобы тест проверил состояние «играет».
/// </summary>
internal sealed class RecordingTurnProcessor : IEmojiRouletteTurnProcessor
{
    private readonly Channel<EmojiRouletteActivation> _played =
        Channel.CreateUnbounded<EmojiRouletteActivation>();

    private readonly TaskCompletionSource _started = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    private int _playedCount;

    /// <summary>Ход ждёт этот сигнал: пока он не завершён, активация играет.</summary>
    public Task Gate { get; set; } = Task.CompletedTask;

    /// <summary>Ход начался хотя бы раз.</summary>
    public Task Started => _started.Task;

    /// <summary>Сколько активаций уже сыграно (не прочитано тестом).</summary>
    public int PlayedCount => Volatile.Read(ref _playedCount);

    public async Task ProcessAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    )
    {
        _started.TrySetResult();
        await Gate.WaitAsync(cancellationToken);
        Interlocked.Increment(ref _playedCount);
        _played.Writer.TryWrite(activation);
    }

    public Task<EmojiRouletteActivation> NextAsync(CancellationToken cancellationToken) =>
        _played.Reader.ReadAsync(cancellationToken).AsTask();
}
