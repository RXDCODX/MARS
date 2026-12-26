using System.Text.Json;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Contracts.Alerts;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Alerts.Tests.Hubs;

/// <summary>
/// Проводная форма Prediction: оверлей читает camelCase и поля из фиксированного
/// контракта, включая исходы с channelPoints.
/// </summary>
public class PredictionWireContractTests
{
    [Fact]
    public void PredictionEvent_SerializesWithCamelCaseOverlayShape()
    {
        var options = new JsonHubProtocolOptions();
        SignalRServiceCollectionExtensions.ConfigureJsonProtocol(options);

        var startedAt = new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero);
        var locksAt = new DateTimeOffset(2026, 1, 2, 10, 5, 0, TimeSpan.Zero);
        var prediction = new PredictionEvent
        {
            Id = "pred-1",
            Title = "Будет ли стрим дольше 4 часов?",
            Phase = "locked",
            StartedAt = startedAt,
            LocksAt = locksAt,
            EndedAt = null,
            WinningOutcomeId = null,
            Outcomes =
            [
                new PredictionOutcomeEvent
                {
                    Id = "out-1",
                    Title = "Да",
                    Color = "blue",
                    ChannelPoints = 15000,
                },
            ],
        };

        var json = JsonSerializer.Serialize(prediction, options.PayloadSerializerOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("pred-1", root.GetProperty("id").GetString());
        Assert.Equal("Будет ли стрим дольше 4 часов?", root.GetProperty("title").GetString());
        Assert.Equal("locked", root.GetProperty("phase").GetString());
        Assert.Equal(startedAt, root.GetProperty("startedAt").GetDateTimeOffset());
        Assert.Equal(locksAt, root.GetProperty("locksAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("endedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("winningOutcomeId").ValueKind);

        var outcomes = root.GetProperty("outcomes");
        Assert.Equal(JsonValueKind.Array, outcomes.ValueKind);
        var outcome = Assert.Single(outcomes.EnumerateArray());
        Assert.Equal("out-1", outcome.GetProperty("id").GetString());
        Assert.Equal("Да", outcome.GetProperty("title").GetString());
        Assert.Equal("blue", outcome.GetProperty("color").GetString());
        Assert.Equal(15000, outcome.GetProperty("channelPoints").GetInt64());
    }
}
