using MARS.Twitch.Api.Controllers;
using MARS.Twitch.Tests.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Controllers;

/// <summary>
/// <see cref="TwitchRewardsController.AccessToken"/> — приватное свойство,
/// возвращающее токен из <see cref="TokenService"/>. Проверяется через
/// рефлексию, так как у свойства нет public-геттера.
/// </summary>
public class TwitchRewardsControllerTests
{
    [Fact]
    public async Task AccessTokenReturnsTokenFromService()
    {
        var api = Mock.Of<ITwitchAPI>();
        var tokenService = await TwitchTokenServiceStub.WithTokenAsync(
            "test-access-token",
            TestContext.Current.CancellationToken
        );

        var controller = new TwitchRewardsController(
            api,
            tokenService,
            NullLogger<TwitchRewardsController>.Instance
        );

        var accessTokenProperty = typeof(TwitchRewardsController).GetProperty(
            "AccessToken",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
        )!;
        var result = (string?)accessTokenProperty.GetValue(controller);

        Assert.Equal("test-access-token", result);
    }
}
