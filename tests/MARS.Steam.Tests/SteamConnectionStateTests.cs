using MARS.Steam.Infrastructure.Steam;

namespace MARS.Steam.Tests;

/// <summary>Состояние подключения к Steam: ошибка входа видна health и UI.</summary>
public sealed class SteamConnectionStateTests
{
    [Fact]
    public void SuccessfulLogonClearsPreviousError()
    {
        var state = new SteamConnectionState();

        state.ReportFailure("Steam отказал");

        Assert.Equal("Steam отказал", state.LastError);
        Assert.False(state.Connected);

        state.ReportLoggedOn();

        Assert.Null(state.LastError);
        Assert.True(state.Connected);
        Assert.NotNull(state.LastLogonAt);
    }

    [Fact]
    public void DisconnectKeepsLastErrorButDropsConnection()
    {
        var state = new SteamConnectionState();

        state.ReportLoggedOn();
        state.ReportDisconnected();

        Assert.False(state.Connected);
        Assert.Null(state.LastError);
    }

    [Fact]
    public void FailureAfterLogonIsReported()
    {
        var state = new SteamConnectionState();
        state.ReportLoggedOn();

        state.ReportFailure("Токен отозван");

        Assert.Equal("Токен отозван", state.LastError);
        Assert.False(state.Connected);
    }
}
