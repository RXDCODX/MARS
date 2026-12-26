using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Management;
using MARS.Twitch.Infrastructure.Services.Predictions;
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
/// Helix-адаптер прогнозов на настоящем <see cref="TwitchAPI"/> с подменённым
/// HTTP-слоем: запрос и разбор ответа идут через TwitchLib без сети и реального
/// токена. Живая проверка против Twitch требует OAuth-токена владельца канала
/// со скопом channel:read:predictions, поэтому здесь граница — IHttpCallHandler.
/// </summary>
public class TwitchLibPredictionsApiTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PredictionsAreRequestedForChannelWithOwnerToken()
    {
        var handler = new StubPredictionsHttpHandler();
        var adapter = CreateAdapter(handler);

        var predictions = await adapter.GetPredictionsAsync(Token);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Contains("/predictions?", request.Url, StringComparison.Ordinal);
        Assert.Contains(
            $"broadcaster_id={TwitchConstants.ChannelId}",
            request.Url,
            StringComparison.Ordinal
        );
        Assert.Equal("client-id", request.ClientId);
        Assert.Equal("access-token", request.AccessToken);
        var prediction = Assert.Single(predictions!);
        Assert.Equal("prediction-1", prediction.Id);
        Assert.Equal(PredictionStatus.ACTIVE, prediction.Status);
        Assert.Equal("1000", prediction.Outcomes[0].ChannelPointsVotes.ToString());
    }

    private static TwitchLibPredictionsApi CreateAdapter(IHttpCallHandler handler)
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
            Mock.Of<MARS.Shared.Kernel.Observability.IBusinessActivityLogger>(),
            TimeProvider.System
        )
        {
            Token = new TokenInfo
            {
                AccessToken = "access-token",
                RefreshToken = "refresh-token",
                ExpiresIn = TimeSpan.FromHours(1),
                WhenCreated = DateTime.UtcNow,
            },
        };

        return new TwitchLibPredictionsApi(api, tokenService);
    }

    private sealed class StubPredictionsHttpHandler : IHttpCallHandler
    {
        private const string PredictionsJson = """
            {
              "data": [
                {
                  "id": "prediction-1",
                  "broadcaster_id": "123",
                  "broadcaster_name": "rxdcodx",
                  "broadcaster_login": "rxdcodx",
                  "title": "Вопрос",
                  "winning_outcome_id": null,
                  "outcomes": [
                    {
                      "id": "outcome-1",
                      "title": "Да",
                      "users": 7,
                      "channel_points": 1000,
                      "top_predictors": null,
                      "color": "blue"
                    }
                  ],
                  "prediction_window": 300,
                  "status": "ACTIVE",
                  "created_at": "2026-01-02T10:00:00Z",
                  "ended_at": null,
                  "locked_at": null
                }
              ],
              "pagination": {}
            }
            """;

        public List<(
            string Url,
            string Method,
            string? ClientId,
            string? AccessToken
        )> Requests { get; } = [];

        public Task<KeyValuePair<int, string>> GeneralRequestAsync(
            string url,
            string method,
            string payload = null!,
            ApiVersion api = ApiVersion.Helix,
            string clientId = null!,
            string accessToken = null!
        )
        {
            Requests.Add((url, method, clientId, accessToken));
            return Task.FromResult(new KeyValuePair<int, string>(200, PredictionsJson));
        }

        public Task PutBytesAsync(string url, byte[] payload) => Task.CompletedTask;

        public Task<int> RequestReturnResponseCodeAsync(
            string url,
            string method,
            List<KeyValuePair<string, string>> getParams = null!
        ) => Task.FromResult(200);
    }
}
