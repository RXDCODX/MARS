using MARS.Steam.Infrastructure.Steam;

namespace MARS.Steam.Tests;

/// <summary>
/// Ожидание кода Steam Guard: тип кода сообщает Steam, а код приходит следующим
/// HTTP-запросом.
/// </summary>
public sealed class SteamGuardAuthenticatorTests
{
    [Fact]
    public async Task DeviceCodeRequestWaitsForSubmittedCode()
    {
        var authenticator = new SteamGuardAuthenticator();

        var codeTask = authenticator.GetDeviceCodeAsync(previousCodeWasIncorrect: false);

        Assert.True(authenticator.NeedsCode);
        Assert.Equal("device", authenticator.CodeKind);
        Assert.Null(authenticator.EmailDomain);

        authenticator.Submit("12345");

        Assert.Equal("12345", await codeTask);
        Assert.False(authenticator.NeedsCode);
    }

    [Fact]
    public async Task EmailCodeRequestReportsEmailDomain()
    {
        var authenticator = new SteamGuardAuthenticator();

        var codeTask = authenticator.GetEmailCodeAsync("mars@example.invalid", false);

        Assert.Equal("email", authenticator.CodeKind);
        Assert.Equal("mars@example.invalid", authenticator.EmailDomain);

        authenticator.Submit("ABCDE");

        Assert.Equal("ABCDE", await codeTask);
    }

    [Fact]
    public async Task RepeatedRequestAfterWrongCodeWaitsAgain()
    {
        var authenticator = new SteamGuardAuthenticator();

        var first = authenticator.GetDeviceCodeAsync(false);
        authenticator.Submit("wrong");

        Assert.Equal("wrong", await first);

        var second = authenticator.GetDeviceCodeAsync(previousCodeWasIncorrect: true);

        Assert.True(authenticator.NeedsCode);

        authenticator.Submit("right");

        Assert.Equal("right", await second);
    }

    [Fact]
    public async Task DeviceConfirmationIsNotAcceptedAutomatically()
    {
        var authenticator = new SteamGuardAuthenticator();

        Assert.False(await authenticator.AcceptDeviceConfirmationAsync());
    }
}
