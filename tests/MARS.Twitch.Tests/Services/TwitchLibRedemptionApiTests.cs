using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Management;
using MARS.Twitch.Infrastructure.Services.Rewards;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api;
using TwitchLib.Api.Core;
using TwitchLib.Api.Core.Enums;
using TwitchLib.Api.Core.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Helix-адаптер возврата погашений на настоящем <see cref="TwitchAPI"/> с
/// подменённым HTTP-слоем: параметры запросов и разбор ответов идут через
/// TwitchLib, но сеть и реальный токен Twitch не нужны.
/// </summary>
public class TwitchLibRedemptionApiTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ManageableRewardsAreRequestedWithHelixFlag()
    {
        var handler = new StubRedemptionHttpHandler();
        var adapter = CreateAdapter(handler);

        var rewards = await adapter.GetManageableRewardsAsync(Token);

        Assert.Equal(["reward-1", "reward-2"], rewards.Select(reward => reward.Id));
        Assert.Contains(
            "only_manageable_rewards=true",
            Assert.Single(handler.Requests).Url,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task UnfulfilledRedemptionsFollowCursorAndMapItems()
    {
        var handler = new StubRedemptionHttpHandler();
        var adapter = CreateAdapter(handler);

        var first = await adapter.GetUnfulfilledRedemptionsAsync("reward-1", null, Token);
        var second = await adapter.GetUnfulfilledRedemptionsAsync("reward-1", first.Cursor, Token);

        Assert.Equal("cursor-1", first.Cursor);
        Assert.Equal(
            [
                new RedemptionRef("redemption-1", "user-1", 100),
                new RedemptionRef("redemption-2", "user-2", 150),
            ],
            first.Items
        );
        Assert.Null(second.Cursor);
        Assert.Equal([new RedemptionRef("redemption-3", "user-1", 200)], second.Items);
        Assert.Contains("status=UNFULFILLED", handler.Requests[0].Url, StringComparison.Ordinal);
        Assert.Contains("after=cursor-1", handler.Requests[1].Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CancelRedemptionsSendsPatchAndMapsCanceledCosts()
    {
        var handler = new StubRedemptionHttpHandler();
        var adapter = CreateAdapter(handler);

        var canceled = await adapter.CancelRedemptionsAsync(
            "reward-1",
            ["redemption-1", "redemption-3"],
            Token
        );

        Assert.Equal(
            [
                new CanceledRedemption("redemption-1", 100),
                new CanceledRedemption("redemption-3", 200),
            ],
            canceled
        );
        var request = Assert.Single(handler.Requests);
        Assert.Equal("PATCH", request.Method);
        Assert.Contains("id=redemption-1", request.Url, StringComparison.Ordinal);
        Assert.Contains("id=redemption-3", request.Url, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(request.Payload));
    }

    private static TwitchLibRedemptionApi CreateAdapter(IHttpCallHandler handler)
    {
        var api = new TwitchAPI(
            NullLoggerFactory.Instance,
            new NoOpRateLimiter(),
            new ApiSettings { ClientId = "client-id" },
            handler
        );
        var tokenService = new TokenService(
            api,
            NullLogger<TokenService>.Instance,
            Mock.Of<IDbContextFactory<TwitchDbContext>>(),
            new ConfigurationBuilder().Build(),
            Mock.Of<ITwitchAuthNotifier>(),
            Mock.Of<IBusinessActivityLogger>(),
            TimeProvider.System
        )
        {
            // Токен кладём в слот напрямую: адаптеру нужен только он, база не нужна.
            Token = new TokenInfo
            {
                AccessToken = "access-token",
                RefreshToken = "refresh-token",
                ExpiresIn = TimeSpan.FromHours(1),
                WhenCreated = DateTime.UtcNow,
            },
        };

        return new TwitchLibRedemptionApi(api, tokenService);
    }

    private sealed class StubRedemptionHttpHandler : IHttpCallHandler
    {
        private const string RewardsJson = """
            {
              "data": [
                { "id": "reward-1", "title": "Награда 1", "cost": 100 },
                { "id": "reward-2", "title": "Награда 2", "cost": 200 }
              ]
            }
            """;

        private const string FirstRedemptionsPageJson = """
            {
              "data": [
                {
                  "id": "redemption-1",
                  "user_id": "user-1",
                  "user_login": "user",
                  "user_name": "User",
                  "reward": { "id": "reward-1", "title": "Награда 1", "cost": 100 },
                  "status": "UNFULFILLED"
                },
                {
                  "id": "redemption-2",
                  "user_id": "user-2",
                  "user_login": "other",
                  "user_name": "Other",
                  "reward": { "id": "reward-1", "title": "Награда 1", "cost": 150 },
                  "status": "UNFULFILLED"
                }
              ],
              "pagination": { "cursor": "cursor-1" }
            }
            """;

        private const string SecondRedemptionsPageJson = """
            {
              "data": [
                {
                  "id": "redemption-3",
                  "user_id": "user-1",
                  "user_login": "user",
                  "user_name": "User",
                  "reward": { "id": "reward-1", "title": "Награда 1", "cost": 200 },
                  "status": "UNFULFILLED"
                }
              ],
              "pagination": {}
            }
            """;

        private const string CanceledRedemptionsJson = """
            {
              "data": [
                {
                  "id": "redemption-1",
                  "user_id": "user-1",
                  "reward": { "id": "reward-1", "title": "Награда 1", "cost": 100 },
                  "status": "CANCELED"
                },
                {
                  "id": "redemption-3",
                  "user_id": "user-1",
                  "reward": { "id": "reward-1", "title": "Награда 1", "cost": 200 },
                  "status": "CANCELED"
                }
              ]
            }
            """;

        public List<(string Url, string Method, string Payload)> Requests { get; } = [];

        public Task<KeyValuePair<int, string>> GeneralRequestAsync(
            string url,
            string method,
            string payload = "",
            ApiVersion api = ApiVersion.Helix,
            string clientId = "",
            string accessToken = ""
        )
        {
            Requests.Add((url, method, payload));

            var body = url.Contains(
                "/channel_points/custom_rewards/redemptions",
                StringComparison.Ordinal
            )
                ? method == "PATCH"
                    ? CanceledRedemptionsJson
                    : url.Contains("after=cursor-1", StringComparison.Ordinal)
                        ? SecondRedemptionsPageJson
                        : FirstRedemptionsPageJson
                : RewardsJson;

            return Task.FromResult(new KeyValuePair<int, string>(200, body));
        }

        public Task PutBytesAsync(string url, byte[] payload) => Task.CompletedTask;

        public Task<int> RequestReturnResponseCodeAsync(
            string url,
            string method,
            List<KeyValuePair<string, string>> getParams = null!
        ) => Task.FromResult(200);
    }
}
