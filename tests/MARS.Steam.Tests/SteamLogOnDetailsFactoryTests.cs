using MARS.Steam.Infrastructure.Steam;

namespace MARS.Steam.Tests;

/// <summary>
/// Данные входа по refresh token: SteamKit2 требует имя аккаунта вместе с
/// токеном, иначе <c>LogOn</c> бросает исключение до сети.
/// </summary>
public sealed class SteamLogOnDetailsFactoryTests
{
    [Fact]
    public void CreatesDetailsFromAccountNameAndToken()
    {
        var details = SteamLogOnDetailsFactory.Create("  mars  ", "token");

        Assert.NotNull(details);
        Assert.Equal("mars", details.Username);
        Assert.Equal("token", details.AccessToken);
        Assert.True(details.ShouldRememberPassword);
    }

    [Theory]
    [InlineData(null, "token")]
    [InlineData("", "token")]
    [InlineData("   ", "token")]
    public void MissingAccountNameIsRejectedInsteadOfThrowing(string? accountName, string token)
    {
        Assert.Null(SteamLogOnDetailsFactory.Create(accountName, token));
    }

    [Theory]
    [InlineData("mars", null)]
    [InlineData("mars", "")]
    public void MissingTokenIsRejected(string accountName, string? token)
    {
        Assert.Null(SteamLogOnDetailsFactory.Create(accountName, token));
    }
}
