using MARS.Twitch.Models;
using Microsoft.Extensions.Hosting;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Очередь Эмодзи-рулетки: одна игра за раз, FIFO, кулдаун и одно место на
/// зрителя проверяются при взятии из очереди.
/// </summary>
/// <remarks>
/// Заблокированный кулдауном зритель остаётся в очереди, а играет первый
/// готовый: иначе один зритель на кулдауне задерживал бы всех остальных.
/// Ход выполняет фоновый цикл, поэтому редемпшен обрабатывается сразу.
/// </remarks>
public sealed class EmojiRouletteQueue(
    IEmojiRouletteTurnProcessor turnProcessor,
    EmojiRouletteCooldowns cooldowns,
    TimeProvider timeProvider,
    ILogger<EmojiRouletteQueue> logger
) : BackgroundService
{
    /// <summary>Длительность хода: столько оверлей проигрывает анимацию барабанов.</summary>
    public TimeSpan TurnInterval { get; init; } = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Максимальный кусок ожидания кулдауна: новый редемпшен не должен ждать
    /// конца чужого пятиминутного кулдауна, чтобы попасть в очередь.
    /// </summary>
    private static readonly TimeSpan MaxCooldownSlice = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();
    private readonly Queue<EmojiRouletteActivation> _pending = new();
    private readonly HashSet<string> _slotOwners = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _signal = new(0);

    /// <summary>
    /// Ставит обычное погашение в очередь. false означает, что у зрителя уже
    /// есть рулетка в очереди или на экране: повтор игнорируется, баллы не
    /// возвращаются.
    /// </summary>
    public bool TryEnqueueRedemption(TwitchUserDto user, string? rewardId, string? messageId)
    {
        ArgumentNullException.ThrowIfNull(user);

        lock (_lock)
        {
            if (!_slotOwners.Add(user.TwitchId))
            {
                return false;
            }

            _pending.Enqueue(new EmojiRouletteActivation(user, rewardId, messageId, false));
        }

        _signal.Release();
        return true;
    }

    /// <summary>
    /// Ставит командную активацию в очередь. Команда администратора обходит и
    /// кулдаун, и ограничение одного места, но играет в общем порядке.
    /// </summary>
    public void EnqueueCommand(TwitchUserDto user)
    {
        ArgumentNullException.ThrowIfNull(user);

        lock (_lock)
        {
            _pending.Enqueue(new EmojiRouletteActivation(user, null, null, true));
        }

        _signal.Release();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            EmojiRouletteActivation? activation;
            TimeSpan wait;

            lock (_lock)
            {
                activation = TakeNextLocked(out wait);
            }

            if (activation is null)
            {
                if (!await WaitForWorkAsync(wait, stoppingToken))
                {
                    break;
                }

                continue;
            }

            if (!activation.IsCommand)
            {
                cooldowns.MarkStarted(activation.User.TwitchId);
            }

            try
            {
                await turnProcessor.ProcessAsync(activation, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "EmojiRoulette: ход для {UserId} упал",
                    activation.User.TwitchId
                );
            }
            finally
            {
                ReleaseSlot(activation);
            }

            if (TurnInterval > TimeSpan.Zero && !await WaitAsync(TurnInterval, stoppingToken))
            {
                break;
            }
        }
    }

    /// <summary>
    /// Первая готовая активация в порядке очереди. Заблокированные кулдауном
    /// пропускаются и остаются на местах; если готовых нет, возвращается
    /// ближайшее оставшееся ожидание.
    /// </summary>
    private EmojiRouletteActivation? TakeNextLocked(out TimeSpan wait)
    {
        wait = TimeSpan.Zero;

        if (_pending.Count == 0)
        {
            return null;
        }

        var items = _pending.ToList();
        var selectedIndex = -1;
        var earliest = TimeSpan.MaxValue;

        for (var index = 0; index < items.Count; index++)
        {
            if (items[index].IsCommand)
            {
                selectedIndex = index;
                break;
            }

            var remaining = cooldowns.Remaining(items[index].User.TwitchId);
            if (remaining <= TimeSpan.Zero)
            {
                selectedIndex = index;
                break;
            }

            if (remaining < earliest)
            {
                earliest = remaining;
            }
        }

        if (selectedIndex < 0)
        {
            wait = earliest == TimeSpan.MaxValue ? TimeSpan.Zero : earliest;
            return null;
        }

        var selected = items[selectedIndex];
        items.RemoveAt(selectedIndex);
        _pending.Clear();
        foreach (var item in items)
        {
            _pending.Enqueue(item);
        }

        return selected;
    }

    private void ReleaseSlot(EmojiRouletteActivation activation)
    {
        if (activation.IsCommand)
        {
            return;
        }

        lock (_lock)
        {
            _slotOwners.Remove(activation.User.TwitchId);
        }
    }

    private async Task<bool> WaitForWorkAsync(TimeSpan wait, CancellationToken stoppingToken)
    {
        try
        {
            if (wait > TimeSpan.Zero)
            {
                var slice = wait < MaxCooldownSlice ? wait : MaxCooldownSlice;
                await Task.Delay(slice, timeProvider, stoppingToken);
            }
            else
            {
                await _signal.WaitAsync(stoppingToken);
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task<bool> WaitAsync(TimeSpan duration, CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(duration, timeProvider, stoppingToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
