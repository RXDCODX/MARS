using System.Text.Json;
using MARS.Twitch.Api.Controllers;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.Predictions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Core.Enums;
using TwitchLib.Api.Helix.Models.Predictions;

namespace MARS.Twitch.Tests.Controllers;

/// <summary>
/// Снимок текущего прогноза канала: оверлей восстанавливает по нему состояние
/// после загрузки и переподключения, поэтому важны и выбор активного/закрытого
/// прогноза, и точная форма полей ответа.
/// </summary>
public class TwitchPredictionsControllerTests
{
    [Fact]
    public async Task ActivePredictionIsReturned()
    {
        var controller = CreateController([
            Prediction("active-1", PredictionStatus.ACTIVE, "2026-01-02T10:00:00Z"),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));

        Assert.NotNull(response.Prediction);
        Assert.Equal("active-1", response.Prediction.Id);
        Assert.Equal("active", response.Prediction.Phase);
    }

    [Fact]
    public async Task ActivePredictionComputesLocksAtFromCreatedAtAndPredictionWindow()
    {
        var controller = CreateController([
            Prediction(
                "active-1",
                PredictionStatus.ACTIVE,
                "2026-01-02T10:00:00Z",
                predictionWindow: "300"
            ),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));

        Assert.NotNull(response.Prediction);
        Assert.Equal("2026-01-02T10:00:00Z", response.Prediction.StartedAt);
        Assert.Equal("2026-01-02T10:05:00.0000000Z", response.Prediction.LocksAt);
    }

    [Theory]
    [InlineData("", "300")]
    [InlineData("not-a-timestamp", "300")]
    [InlineData("2026-01-02T10:00:00Z", null)]
    [InlineData("2026-01-02T10:00:00Z", "abc")]
    [InlineData("2026-01-02T10:00:00Z", "0")]
    [InlineData("2026-01-02T10:00:00Z", "-30")]
    public async Task ActivePredictionWithUnusableLockInputsHasNoLocksAt(
        string createdAt,
        string? predictionWindow
    )
    {
        var controller = CreateController([
            Prediction(
                "active-1",
                PredictionStatus.ACTIVE,
                createdAt,
                predictionWindow: predictionWindow
            ),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));

        Assert.NotNull(response.Prediction);
        Assert.Null(response.Prediction.LocksAt);
    }

    [Fact]
    public async Task LockedPredictionIsReturnedWhenThereIsNoActive()
    {
        var controller = CreateController([
            Prediction(
                "resolved-1",
                PredictionStatus.RESOLVED,
                "2026-01-03T10:00:00Z",
                endedAt: "2026-01-03T11:00:00Z"
            ),
            Prediction(
                "locked-1",
                PredictionStatus.LOCKED,
                "2026-01-02T10:00:00Z",
                lockedAt: "2026-01-02T10:05:00Z"
            ),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));

        Assert.NotNull(response.Prediction);
        Assert.Equal("locked-1", response.Prediction.Id);
        Assert.Equal("locked", response.Prediction.Phase);
        Assert.Equal("2026-01-02T10:05:00Z", response.Prediction.LocksAt);
    }

    [Fact]
    public async Task NoPredictionReturnsNullEnvelope()
    {
        var controller = CreateController([]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));
        var json = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );

        Assert.Null(response.Prediction);
        Assert.Equal("""{"prediction":null}""", json);
    }

    [Fact]
    public async Task OutcomeTimestampsColorAndWinnerAreMapped()
    {
        var outcomes = new[]
        {
            Outcome("outcome-1", "Да", "blue", users: 7, channelPoints: 1500),
            Outcome("outcome-2", "Нет", "pink", users: 3, channelPoints: 250),
        };
        var controller = CreateController([
            Prediction(
                "prediction-1",
                PredictionStatus.ACTIVE,
                "2026-01-02T10:00:00Z",
                lockedAt: null,
                endedAt: null,
                winningOutcomeId: null,
                outcomes: outcomes
            ),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));
        var prediction = Assert.IsType<PredictionSnapshotDto>(response.Prediction);

        Assert.Equal("prediction-1", prediction.Id);
        Assert.Equal("Вопрос prediction-1", prediction.Title);
        Assert.Equal("active", prediction.Phase);
        Assert.Equal("2026-01-02T10:00:00Z", prediction.StartedAt);
        Assert.Null(prediction.LocksAt);
        Assert.Null(prediction.EndedAt);
        Assert.Null(prediction.WinningOutcomeId);
        Assert.Collection(
            prediction.Outcomes,
            outcome =>
            {
                Assert.Equal("outcome-1", outcome.Id);
                Assert.Equal("Да", outcome.Title);
                Assert.Equal("blue", outcome.Color);
                Assert.Equal(1500, outcome.ChannelPoints);
            },
            outcome =>
            {
                Assert.Equal("outcome-2", outcome.Id);
                Assert.Equal("Нет", outcome.Title);
                Assert.Equal("pink", outcome.Color);
                Assert.Equal(250, outcome.ChannelPoints);
            }
        );
    }

    [Fact]
    public async Task MostRecentPredictionIsSelectedWhenMultipleMatch()
    {
        var controller = CreateController([
            Prediction("older", PredictionStatus.ACTIVE, "2026-01-01T10:00:00Z"),
            Prediction("newer", PredictionStatus.ACTIVE, "2026-01-02T10:00:00Z"),
            Prediction("middle", PredictionStatus.ACTIVE, "2026-01-01T12:00:00Z"),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));

        Assert.Equal("newer", response.Prediction?.Id);
    }

    [Fact]
    public async Task ActivePredictionTakesPrecedenceOverNewerLockedPrediction()
    {
        var controller = CreateController([
            Prediction("active", PredictionStatus.ACTIVE, "2026-01-01T10:00:00Z"),
            Prediction("locked", PredictionStatus.LOCKED, "2026-01-02T10:00:00Z"),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));

        Assert.Equal("active", response.Prediction?.Id);
    }

    [Fact]
    public async Task ResponseSerializesToTheFixedCamelCaseEnvelope()
    {
        var outcomes = new[] { Outcome("outcome-1", "Да", "blue", 7, 1500) };
        var controller = CreateController([
            Prediction(
                "prediction-1",
                PredictionStatus.ACTIVE,
                "2026-01-02T10:00:00Z",
                outcomes: outcomes
            ),
        ]);

        var response = Unwrap(await controller.GetCurrent(TestContext.Current.CancellationToken));
        var json = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );
        using var document = JsonDocument.Parse(json);
        var prediction = document.RootElement.GetProperty("prediction");
        var outcome = prediction.GetProperty("outcomes")[0];

        Assert.Equal("prediction-1", prediction.GetProperty("id").GetString());
        Assert.Equal("active", prediction.GetProperty("phase").GetString());
        Assert.Equal("2026-01-02T10:00:00Z", prediction.GetProperty("startedAt").GetString());
        Assert.Equal(1500, outcome.GetProperty("channelPoints").GetInt32());
        Assert.Equal("blue", outcome.GetProperty("color").GetString());
    }

    [Fact]
    public async Task TwitchFailureIsLoggedAndReturnsServiceUnavailable()
    {
        var logger = new Mock<ILogger<TwitchPredictionsController>>();
        var api = new Mock<ITwitchPredictionsApi>();
        api.Setup(instance => instance.GetPredictionsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("401 Unauthorized access-token-secret"));
        var controller = new TwitchPredictionsController(api.Object, logger.Object);

        var result = await controller.GetCurrent(TestContext.Current.CancellationToken);

        var status = Assert.IsType<ObjectResult>(result.Result);
        var response = Assert.IsType<PredictionSnapshotResponse>(status.Value);
        var serialized = JsonSerializer.Serialize(response);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status.StatusCode);
        Assert.Null(response.Prediction);
        Assert.DoesNotContain("access-token-secret", serialized, StringComparison.Ordinal);
        logger.Verify(
            instance =>
                instance.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }

    private static TwitchPredictionsController CreateController(Prediction[] predictions)
    {
        var api = new Mock<ITwitchPredictionsApi>();
        api.Setup(instance => instance.GetPredictionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(predictions);

        return new TwitchPredictionsController(
            api.Object,
            NullLogger<TwitchPredictionsController>.Instance
        );
    }

    private static PredictionSnapshotResponse Unwrap(
        ActionResult<PredictionSnapshotResponse> action
    )
    {
        var ok = Assert.IsType<OkObjectResult>(action.Result);

        return Assert.IsType<PredictionSnapshotResponse>(ok.Value);
    }

    private static Prediction Prediction(
        string id,
        PredictionStatus status,
        string createdAt,
        string? lockedAt = null,
        string? endedAt = null,
        string? winningOutcomeId = null,
        Outcome[]? outcomes = null,
        string? predictionWindow = null
    ) =>
        TwitchLibModels.Create<Prediction>(
            ("Id", id),
            ("Title", "Вопрос " + id),
            ("Status", status),
            ("CreatedAt", createdAt),
            ("LockedAt", lockedAt),
            ("EndedAt", endedAt),
            ("WinningOutcomeId", winningOutcomeId),
            ("Outcomes", outcomes ?? [Outcome("outcome-1", "Да", "blue", 1, 100)]),
            ("PredictionWindow", predictionWindow)
        );

    private static Outcome Outcome(
        string id,
        string title,
        string color,
        int users,
        int channelPoints
    ) =>
        TwitchLibModels.Create<Outcome>(
            ("Id", id),
            ("Title", title),
            ("Color", color),
            ("ChannelPoints", users),
            ("ChannelPointsVotes", channelPoints)
        );
}
