using MARS.Steam.Application.Ports;

namespace MARS.Steam.Tests;

/// <summary>Исход входа: три вида отказа различаются воркером.</summary>
public sealed class SteamLogonResultTests
{
    [Fact]
    public void OkIsSuccessWithoutError()
    {
        var result = SteamLogonResult.Ok();

        Assert.True(result.Success);
        Assert.False(result.RequiresReLogin);
        Assert.Null(result.Error);
    }

    [Fact]
    public void ReLoginRequiredStopsRetries()
    {
        var result = SteamLogonResult.ReLoginRequired("Войдите заново");

        Assert.False(result.Success);
        Assert.True(result.RequiresReLogin);
        Assert.Equal("Войдите заново", result.Error);
    }

    [Fact]
    public void FailureIsRetryable()
    {
        var result = SteamLogonResult.Failed("Нет связи");

        Assert.False(result.Success);
        Assert.False(result.RequiresReLogin);
        Assert.Equal("Нет связи", result.Error);
    }
}
