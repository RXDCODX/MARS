using System.Threading.Channels;
using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Заглушка хода рулетки: складывает сыгранные активации в канал, запоминает
/// возвраты и умеет держать ход открытым, чтобы тест проверил состояния
/// «играет» и «ходы не пересекаются».
/// </summary>
internal sealed class RecordingTurnProcessor : IEmojiRouletteTurnProcessor
{
    private readonly Channel<EmojiRouletteActivation> _played =
        Channel.CreateUnbounded<EmojiRouletteActivation>();

    private readonly List<EmojiRouletteActivation> _refunded = [];
    private readonly TaskCompletionSource _started = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    private int _playedCount;
    private int _startedCount;

    /// <summary>Ход ждёт этот сигнал: пока он не завершён, активация играет.</summary>
    public Task Gate { get; set; } = Task.CompletedTask;

    /// <summary>Ход начался хотя бы раз.</summary>
    public Task Started => _started.Task;

    /// <summary>Сколько ходов начато.</summary>
    public int StartedCount => Volatile.Read(ref _startedCount);

    /// <summary>Сколько активаций уже сыграно (не прочитано тестом).</summary>
    public int PlayedCount => Volatile.Read(ref _playedCount);

    /// <summary>Активации, возвращённые при остановке очереди.</summary>
    public IReadOnlyList<EmojiRouletteActivation> Refunded
    {
        get
        {
            lock (_refunded)
            {
                return [.. _refunded];
            }
        }
    }

    public async Task<bool> ProcessAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    )
    {
        _started.TrySetResult();
        Interlocked.Increment(ref _startedCount);
        await Gate.WaitAsync(cancellationToken);
        Interlocked.Increment(ref _playedCount);
        _played.Writer.TryWrite(activation);
        return true;
    }

    public Task RefundDroppedAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    )
    {
        lock (_refunded)
        {
            _refunded.Add(activation);
        }

        return Task.CompletedTask;
    }

    public Task<EmojiRouletteActivation> NextAsync(CancellationToken cancellationToken) =>
        _played.Reader.ReadAsync(cancellationToken).AsTask();
}
