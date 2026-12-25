using System.Collections;
using System.Reflection;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Interaction;
using MARS.Shared.Constants.Discord;
using Moq;

namespace MARS.Discord.Tests.Services.Interaction;

public sealed class DiscordInteractionRegistryTests
{
    [Fact]
    public void RegisterReturnsRandomCorrelationAndFindsSession()
    {
        var time = new ManualTimerTimeProvider();
        using var registry = new DiscordInteractionRegistry(time);
        var session = Mock.Of<IDiscordInteractionSession>();
        var otherSession = Mock.Of<IDiscordInteractionSession>();

        var first = registry.Register(session);
        var second = registry.Register(otherSession);

        Assert.NotEqual(first, second);
        Assert.True(registry.TryGet(first, out var found));
        Assert.Same(session, found);
        Assert.True(registry.TryGet(second, out var foundSecond));
        Assert.Same(otherSession, foundSecond);
    }

    [Fact]
    public void SessionIsReusedUntilExpiryAndThenRemoved()
    {
        var time = new ManualTimerTimeProvider();
        using var registry = new DiscordInteractionRegistry(time);
        var session = Mock.Of<IDiscordInteractionSession>();
        var correlationId = registry.Register(session);

        time.UtcNow = time.UtcNow.Add(DiscordInteractionConstants.CorrelationLifetime);
        Assert.False(registry.TryGet(correlationId, out var expired));
        Assert.Null(expired);

        // Повторное обращение после удаления тоже не находит запись.
        Assert.False(registry.TryGet(correlationId, out _));
    }

    [Fact]
    public void SessionSurvivesRepeatedCallsBeforeExpiry()
    {
        var time = new ManualTimerTimeProvider();
        using var registry = new DiscordInteractionRegistry(time);
        var session = Mock.Of<IDiscordInteractionSession>();
        var correlationId = registry.Register(session);

        time.UtcNow = time.UtcNow.AddMinutes(1);

        Assert.True(registry.TryGet(correlationId, out var first));
        Assert.True(registry.TryGet(correlationId, out var second));
        Assert.Same(session, first);
        Assert.Same(session, second);
    }

    [Fact]
    public void RegisterCleansExpiredEntriesAndRemoveForgetsSession()
    {
        var time = new ManualTimerTimeProvider();
        using var registry = new DiscordInteractionRegistry(time);
        var oldCorrelation = registry.Register(Mock.Of<IDiscordInteractionSession>());
        time.UtcNow = time.UtcNow.Add(DiscordInteractionConstants.CorrelationLifetime);
        var freshCorrelation = registry.Register(Mock.Of<IDiscordInteractionSession>());

        Assert.False(registry.TryGet(oldCorrelation, out _));
        Assert.True(registry.TryGet(freshCorrelation, out _));
        Assert.True(registry.Remove(freshCorrelation));
        Assert.False(registry.TryGet(freshCorrelation, out _));
        Assert.False(registry.Remove(freshCorrelation));
    }

    /// <summary>
    /// Токен хранится только до TTL interaction: запись удаляет таймер, даже
    /// если после Register/TryGet к реестру больше не обращались.
    /// </summary>
    [Fact]
    public void TimerRemovesExpiredSessionWithoutNewRequests()
    {
        var time = new ManualTimerTimeProvider();
        using var registry = new DiscordInteractionRegistry(time);
        registry.Register(Mock.Of<IDiscordInteractionSession>());

        Assert.Equal(1, EntryCount(registry));

        time.UtcNow = time.UtcNow.Add(
            DiscordInteractionConstants.CorrelationLifetime - TimeSpan.FromSeconds(1)
        );
        Assert.Equal(1, EntryCount(registry));

        time.UtcNow = time.UtcNow.Add(TimeSpan.FromSeconds(1));
        Assert.Equal(0, EntryCount(registry));
    }

    [Fact]
    public void DisposeClearsEntriesAndStopsTimer()
    {
        var time = new ManualTimerTimeProvider();
        var registry = new DiscordInteractionRegistry(time);
        registry.Register(Mock.Of<IDiscordInteractionSession>());

        registry.Dispose();
        time.UtcNow = time.UtcNow.Add(DiscordInteractionConstants.CorrelationLifetime);

        Assert.Equal(0, EntryCount(registry));
    }

    private static int EntryCount(DiscordInteractionRegistry registry)
    {
        var field = typeof(DiscordInteractionRegistry).GetField(
            "_entries",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        return ((ICollection)field!.GetValue(registry)!).Count;
    }
}
