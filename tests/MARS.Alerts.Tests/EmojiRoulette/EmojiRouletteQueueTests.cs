using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;
using MARS.Twitch.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Очередь Эмодзи-рулетки: FIFO, пропуск зрителя на кулдауне, обход кулдауна и
/// одного места командой, отказ повторной активации, пауза между ходами,
/// отсутствие наложения ходов и возврат при остановке хоста.
/// </summary>
public class EmojiRouletteQueueTests
{
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
    );

    private readonly EmojiRouletteCooldowns _cooldowns;
    private readonly RecordingTurnProcessor _processor = new();

    public EmojiRouletteQueueTests() => _cooldowns = new EmojiRouletteCooldowns(_time);

    [Fact]
    public async Task QueuePlaysActivationsInFifoOrder()
    {
        await WithQueueAsync(async queue =>
        {
            var ct = TestContext.Current.CancellationToken;

            Assert.True(queue.TryEnqueueRedemption(User("A"), "reward", "m1", 8));
            Assert.True(queue.TryEnqueueRedemption(User("B"), "reward", "m2", 8));
            Assert.True(queue.TryEnqueueRedemption(User("C"), "reward", "m3", 8));

            Assert.Equal("A", (await NextPlayedAsync(ct)).User.TwitchId);
            Assert.Equal("B", (await NextPlayedAsync(ct)).User.TwitchId);
            Assert.Equal("C", (await NextPlayedAsync(ct)).User.TwitchId);
        });
    }

    [Fact]
    public async Task BlockedUserIsSkippedAndPlayedLater()
    {
        await WithQueueAsync(async queue =>
        {
            var ct = TestContext.Current.CancellationToken;

            // A только что играл: он в очереди, но ждёт кулдаун.
            _cooldowns.MarkStarted("A");
            Assert.True(queue.TryEnqueueRedemption(User("A"), "reward", "m1", 8));
            Assert.True(queue.TryEnqueueRedemption(User("B"), "reward", "m2", 8));

            Assert.Equal("B", (await NextPlayedAsync(ct)).User.TwitchId);

            await AdvanceUntilAsync(() => _processor.PlayedCount == 2, TimeSpan.FromMinutes(1));

            Assert.Equal("A", (await NextPlayedAsync(ct)).User.TwitchId);
        });
    }

    /// <summary>
    /// Команда обходит кулдаун и занятое место: ожидание кулдауна прерывается
    /// сигналом очереди, а не досыпает свой срок.
    /// </summary>
    [Fact]
    public async Task CommandBypassesCooldownAndSlotWithoutSettingCooldown()
    {
        await WithQueueAsync(async queue =>
        {
            var ct = TestContext.Current.CancellationToken;

            _cooldowns.MarkStarted("A");
            _time.Advance(TimeSpan.FromMinutes(4));
            Assert.True(queue.TryEnqueueRedemption(User("A"), "reward", "m1", 8));
            queue.EnqueueCommand(User("A"));

            var command = await NextPlayedAsync(ct);

            Assert.True(command.IsCommand);
            // Команда не сдвинула кулдаун: от прежней игры осталась минута.
            Assert.Equal(TimeSpan.FromMinutes(1), _cooldowns.Remaining("A"));

            // Обычная активация не потерялась и играет, когда кулдаун истёк.
            await AdvanceUntilAsync(() => _processor.PlayedCount == 2, TimeSpan.FromMinutes(1));

            Assert.False((await NextPlayedAsync(ct)).IsCommand);
        });
    }

    [Fact]
    public async Task DuplicateNormalActivationIsRejectedWhileQueuedOrPlaying()
    {
        await WithQueueAsync(async queue =>
        {
            var ct = TestContext.Current.CancellationToken;
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _processor.Gate = gate.Task;

            Assert.True(queue.TryEnqueueRedemption(User("A"), "reward", "m1", 8));
            Assert.False(queue.TryEnqueueRedemption(User("A"), "reward", "m2", 8));

            await _processor.Started.WaitAsync(TimeSpan.FromSeconds(10), ct);
            Assert.False(queue.TryEnqueueRedemption(User("A"), "reward", "m3", 8));

            gate.SetResult();
            Assert.Equal("A", (await NextPlayedAsync(ct)).User.TwitchId);

            // После хода место освобождается, и новая активация снова проходит.
            var accepted = false;
            for (var attempt = 0; attempt < 100 && !accepted; attempt++)
            {
                accepted = queue.TryEnqueueRedemption(User("A"), "reward", "m4", 8);
                if (!accepted)
                {
                    await Task.Delay(10, ct);
                }
            }

            Assert.True(accepted);
        });
    }

    [Fact]
    public async Task TurnsAreSeparatedByTurnInterval()
    {
        await WithQueueAsync(
            async queue =>
            {
                var ct = TestContext.Current.CancellationToken;

                Assert.True(queue.TryEnqueueRedemption(User("A"), "reward", "m1", 8));
                Assert.True(queue.TryEnqueueRedemption(User("B"), "reward", "m2", 8));

                Assert.Equal("A", (await NextPlayedAsync(ct)).User.TwitchId);
                // B не играет без сдвига времени: идёт пауза между ходами.
                Assert.Equal(1, _processor.PlayedCount);

                await AdvanceUntilAsync(() => _processor.PlayedCount == 2, TimeSpan.FromMinutes(1));

                Assert.Equal("B", (await NextPlayedAsync(ct)).User.TwitchId);
            },
            turnInterval: TimeSpan.FromMinutes(1)
        );
    }

    /// <summary>
    /// Ходы идут строго по одному: пока первый висит на Gate, второй не начинается.
    /// </summary>
    [Fact]
    public async Task TurnsNeverOverlap()
    {
        await WithQueueAsync(async queue =>
        {
            var ct = TestContext.Current.CancellationToken;
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _processor.Gate = gate.Task;

            Assert.True(queue.TryEnqueueRedemption(User("A"), "reward", "m1", 8));
            Assert.True(queue.TryEnqueueRedemption(User("B"), "reward", "m2", 8));

            await _processor.Started.WaitAsync(TimeSpan.FromSeconds(10), ct);
            await Task.Delay(100, ct);

            Assert.Equal(1, _processor.StartedCount);
            Assert.Equal(0, _processor.PlayedCount);

            gate.SetResult();

            Assert.Equal("A", (await NextPlayedAsync(ct)).User.TwitchId);
            Assert.Equal("B", (await NextPlayedAsync(ct)).User.TwitchId);
        });
    }

    /// <summary>
    /// Остановка хоста не теряет баллы: прерванный ход и активации из очереди
    /// возвращаются, места зрителей освобождаются.
    /// </summary>
    [Fact]
    public async Task ShutdownRefundsQueuedActivations()
    {
        await WithQueueAsync(async queue =>
        {
            var ct = TestContext.Current.CancellationToken;
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _processor.Gate = gate.Task;

            Assert.True(queue.TryEnqueueRedemption(User("A"), "reward", "m1", 8));
            Assert.True(queue.TryEnqueueRedemption(User("B"), "reward", "m2", 8));
            await _processor.Started.WaitAsync(TimeSpan.FromSeconds(10), ct);

            await queue.StopAsync(CancellationToken.None);

            Assert.Equal(["A", "B"], _processor.Refunded.Select(item => item.User.TwitchId));
        });
    }

    private async Task WithQueueAsync(
        Func<EmojiRouletteQueue, Task> body,
        TimeSpan? turnInterval = null
    )
    {
        using var queue = new EmojiRouletteQueue(
            _processor,
            _cooldowns,
            _time,
            NullLogger<EmojiRouletteQueue>.Instance
        )
        {
            TurnInterval = turnInterval ?? TimeSpan.Zero,
        };

        await queue.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await body(queue);
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Сдвигает время шагами, пока условие не наступит: таймер ожидания
    /// регистрируется воркером асинхронно, поэтому сдвиг повторяется.
    /// </summary>
    private async Task AdvanceUntilAsync(Func<bool> condition, TimeSpan step)
    {
        var ct = TestContext.Current.CancellationToken;

        for (var attempt = 0; attempt < 100 && !condition(); attempt++)
        {
            _time.Advance(step);
            await Task.Delay(10, ct);
        }

        Assert.True(condition(), "Условие не наступило за отведённые шаги времени.");
    }

    private Task<EmojiRouletteActivation> NextPlayedAsync(CancellationToken ct) =>
        _processor.NextAsync(ct).WaitAsync(TimeSpan.FromSeconds(10), ct);

    private static TwitchUserDto User(string id) =>
        new()
        {
            TwitchId = id,
            UserLogin = id.ToLowerInvariant(),
            DisplayName = id,
        };
}
