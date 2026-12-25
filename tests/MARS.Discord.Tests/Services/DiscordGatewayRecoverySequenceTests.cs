using MARS.Discord.Infrastructure.Services.Gateway;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Порядок восстановления gateway: штатный ReconnectAsync с подтверждением,
/// и только при неудаче — Dispose старого клиента и пересоздание.
/// </summary>
public class DiscordGatewayRecoverySequenceTests
{
    private readonly List<string> _calls = [];
    private readonly DiscordGatewayRecoverySequence _sequence = new(NullLogger.Instance);

    [Fact]
    public async Task SoftReconnectDoesNotRebuildWhenConfirmed()
    {
        var result = await RunAsync(
            hasExistingClient: true,
            forceRebuild: false,
            softResult: true,
            rebuildResult: true
        );

        Assert.True(result);
        Assert.Equal(["soft"], _calls);
    }

    [Fact]
    public async Task FailedSoftReconnectDisposesThenRebuilds()
    {
        var result = await RunAsync(
            hasExistingClient: true,
            forceRebuild: false,
            softResult: false,
            rebuildResult: true
        );

        Assert.True(result);
        Assert.Equal(["soft", "dispose", "rebuild"], _calls);
    }

    [Fact]
    public async Task ForcedRebuildSkipsSoftReconnect()
    {
        var result = await RunAsync(
            hasExistingClient: true,
            forceRebuild: true,
            softResult: true,
            rebuildResult: true
        );

        Assert.True(result);
        Assert.Equal(["dispose", "rebuild"], _calls);
    }

    [Fact]
    public async Task MissingClientOnlyBuildsNewOne()
    {
        var result = await RunAsync(
            hasExistingClient: false,
            forceRebuild: false,
            softResult: true,
            rebuildResult: true
        );

        Assert.True(result);
        Assert.Equal(["rebuild"], _calls);
    }

    [Fact]
    public async Task FailedRebuildReturnsFalse()
    {
        var result = await RunAsync(
            hasExistingClient: true,
            forceRebuild: false,
            softResult: false,
            rebuildResult: false
        );

        Assert.False(result);
        Assert.Equal(["soft", "dispose", "rebuild"], _calls);
    }

    private Task<bool> RunAsync(
        bool hasExistingClient,
        bool forceRebuild,
        bool softResult,
        bool rebuildResult
    ) =>
        _sequence.RecoverAsync(
            hasExistingClient,
            forceRebuild,
            trySoftReconnect: _ =>
            {
                _calls.Add("soft");
                return Task.FromResult(softResult);
            },
            disposeExisting: () =>
            {
                _calls.Add("dispose");
                return Task.CompletedTask;
            },
            rebuildAndConnect: _ =>
            {
                _calls.Add("rebuild");
                return Task.FromResult(rebuildResult);
            },
            TestContext.Current.CancellationToken
        );
}
