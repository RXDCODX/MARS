using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Management;
using MARS.Twitch.Infrastructure.Services.StreamManagement;
using MARS.Twitch.Models;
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
/// Смена категории на настоящем <see cref="TwitchAPI"/> с подменённым HTTP-слоем:
/// проверяется точное совпадение через Get Games, выбор наиболее подходящей
/// категории через Search Categories и запрос PATCH с найденным game_id.
/// </summary>
public class TwitchStreamManagementServiceGameTests
{
    private const string GamesUrlPrefix = "https://api.twitch.tv/helix/games";
    private const string SearchCategoriesUrlPrefix =
        "https://api.twitch.tv/helix/search/categories";
    private const string Tekken8Json = """
        {
          "data": [
            {
              "id": "538054672",
              "name": "Tekken 8",
              "box_art_url": "https://static-cdn.jtvnw.net/ttv-boxart/538054672.jpg",
              "igdb_id": "0"
            }
          ]
        }
        """;
    private const string EmptyGamesJson = """{"data":[]}""";
    private const string SearchGamesJson = """
        {
          "data": [
            {
              "id": "27471",
              "name": "Minecraft",
              "box_art_url": "https://static-cdn.jtvnw.net/ttv-boxart/27471.jpg"
            },
            {
              "id": "1",
              "name": "Minecraft Dungeons",
              "box_art_url": "https://static-cdn.jtvnw.net/ttv-boxart/1.jpg"
            }
          ]
        }
        """;
    private const string UnrelatedFirstSearchJson = """
        {
          "data": [
            {
              "id": "9",
              "name": "Portal",
              "box_art_url": "https://static-cdn.jtvnw.net/ttv-boxart/9.jpg"
            },
            {
              "id": "27471",
              "name": "Minecraft",
              "box_art_url": "https://static-cdn.jtvnw.net/ttv-boxart/27471.jpg"
            }
          ]
        }
        """;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExactGameNameChangesCategoryWithGameId()
    {
        var handler = new StubHttpHandler(
            (url, method) =>
                url.StartsWith(GamesUrlPrefix, StringComparison.Ordinal)
                    ? (200, Tekken8Json)
                    : (204, string.Empty)
        );
        var service = CreateService(handler);

        var result = await service.ChangeStreamGameAsync("tekken 8");

        Assert.True(result.Success);
        Assert.Equal("Tekken 8", result.GameName);
        Assert.False(result.IsFailure);

        var gamesRequest = Assert.Single(
            handler.Requests,
            request => request.Url.StartsWith(GamesUrlPrefix, StringComparison.Ordinal)
        );
        Assert.Contains("name=tekken%208", gamesRequest.Url, StringComparison.Ordinal);
        Assert.Equal("access-token", gamesRequest.AccessToken);

        var patchRequest = Assert.Single(handler.Requests, request => request.Method == "PATCH");
        Assert.Contains(
            $"broadcaster_id={TwitchConstants.ChannelId}",
            patchRequest.Url,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "\"game_id\":\"538054672\"",
            patchRequest.Payload,
            StringComparison.Ordinal
        );
        Assert.Equal("access-token", patchRequest.AccessToken);
    }

    [Fact]
    public async Task PartialNameSearchesCategoriesAndChangesToPrefixMatch()
    {
        var handler = new StubHttpHandler(
            (url, _) =>
                url.StartsWith(GamesUrlPrefix, StringComparison.Ordinal) ? (200, EmptyGamesJson)
                : url.StartsWith(SearchCategoriesUrlPrefix, StringComparison.Ordinal)
                    ? (200, SearchGamesJson)
                : (204, string.Empty)
        );
        var service = CreateService(handler);

        var result = await service.ChangeStreamGameAsync("minecraft d");

        Assert.True(result.Success);
        Assert.Equal("Minecraft Dungeons", result.GameName);
        Assert.False(result.IsFailure);

        var searchRequest = Assert.Single(
            handler.Requests,
            request => request.Url.StartsWith(SearchCategoriesUrlPrefix, StringComparison.Ordinal)
        );
        Assert.Contains("query=minecraft%20d", searchRequest.Url, StringComparison.Ordinal);
        Assert.Equal("access-token", searchRequest.AccessToken);

        var patchRequest = Assert.Single(handler.Requests, request => request.Method == "PATCH");
        Assert.Contains("\"game_id\":\"1\"", patchRequest.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ContainsMatchBeatsEarlierUnrelatedSearchResult()
    {
        var handler = new StubHttpHandler(
            (url, _) =>
                url.StartsWith(GamesUrlPrefix, StringComparison.Ordinal)
                    ? (200, EmptyGamesJson)
                    : (200, UnrelatedFirstSearchJson)
        );
        var service = CreateService(handler);

        var result = await service.ChangeStreamGameAsync("craft");

        Assert.True(result.Success);
        Assert.Equal("Minecraft", result.GameName);

        var patchRequest = Assert.Single(handler.Requests, request => request.Method == "PATCH");
        Assert.Contains("\"game_id\":\"27471\"", patchRequest.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchWithoutNameMatchTakesFirstTwitchResult()
    {
        var handler = new StubHttpHandler(
            (url, _) =>
                url.StartsWith(GamesUrlPrefix, StringComparison.Ordinal)
                    ? (200, EmptyGamesJson)
                    : (200, SearchGamesJson)
        );
        var service = CreateService(handler);

        var result = await service.ChangeStreamGameAsync("куб");

        Assert.True(result.Success);
        Assert.Equal("Minecraft", result.GameName);
    }

    [Fact]
    public async Task UnknownGameIsNotFound()
    {
        var handler = new StubHttpHandler((_, _) => (200, EmptyGamesJson));
        var service = CreateService(handler);

        var result = await service.ChangeStreamGameAsync("Несуществующая игра");

        Assert.False(result.Success);
        Assert.False(result.IsFailure);
        Assert.DoesNotContain(handler.Requests, request => request.Method == "PATCH");
        Assert.Contains(
            handler.Requests,
            request => request.Url.StartsWith(SearchCategoriesUrlPrefix, StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task TwitchErrorIsReportedAsFailure()
    {
        var handler = new StubHttpHandler(
            (_, _) =>
                (401, """{"error":"Unauthorized","status":401,"message":"Invalid OAuth token"}""")
        );
        var service = CreateService(handler);

        var result = await service.ChangeStreamGameAsync("Tekken 8");

        Assert.False(result.Success);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task CurrentGameNameIsReadFromChannelInformation()
    {
        var handler = new StubHttpHandler(
            (_, _) =>
                (
                    200,
                    $$"""
                    {
                      "data": [
                        {
                          "broadcaster_id": "{{TwitchConstants.ChannelId}}",
                          "broadcaster_login": "rxdcodx",
                          "broadcaster_name": "rxdcodx",
                          "game_id": "538054672",
                          "game_name": "Tekken 8",
                          "broadcaster_language": "ru",
                          "title": "Трансляция",
                          "delay": 0,
                          "tags": [],
                          "content_classification_labels": [],
                          "is_branded_content": false
                        }
                      ]
                    }
                    """
                )
        );
        var service = CreateService(handler);

        var gameName = await service.GetCurrentGameNameAsync();

        Assert.Equal("Tekken 8", gameName);
    }

    private static TwitchStreamManagementService CreateService(IHttpCallHandler handler)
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
            Token = new TokenInfo
            {
                AccessToken = "access-token",
                RefreshToken = "refresh-token",
                ExpiresIn = TimeSpan.FromHours(1),
                WhenCreated = DateTime.UtcNow,
            },
        };

        return new TwitchStreamManagementService(
            api,
            tokenService,
            NullLogger<TwitchStreamManagementService>.Instance
        );
    }

    private sealed class StubHttpHandler(Func<string, string, (int Status, string Body)> respond)
        : IHttpCallHandler
    {
        public List<(
            string Url,
            string Method,
            string? ClientId,
            string? AccessToken,
            string Payload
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
            Requests.Add((url, method, clientId, accessToken, payload ?? string.Empty));
            var (status, body) = respond(url, method);
            return Task.FromResult(new KeyValuePair<int, string>(status, body));
        }

        public Task PutBytesAsync(string url, byte[] payload) => Task.CompletedTask;

        public Task<int> RequestReturnResponseCodeAsync(
            string url,
            string method,
            List<KeyValuePair<string, string>> getParams = null!
        ) => Task.FromResult(200);
    }
}
