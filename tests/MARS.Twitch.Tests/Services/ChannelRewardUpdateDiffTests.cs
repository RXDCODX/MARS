using MARS.Alerts.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.ChannelRewards;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Синхронизация не должна отправлять PATCH на Twitch, если награда уже совпадает:
/// иначе награды «обновляются» на каждом цикле синхронизации.
/// </summary>
public class ChannelRewardUpdateDiffTests
{
    [Fact]
    public void Совпадающая_Награда_Не_Требует_Обновления()
    {
        var record = Record();
        var def = Definition();
        var remote = Remote();

        Assert.Null(ChannelRewardUpdateDiff.BuildUpdateRequest(record, remote, def));
    }

    [Fact]
    public void IsEnabled_Добавляется_Только_При_Отличии()
    {
        var record = Record();
        var def = Definition();
        var remote = Remote(isEnabled: false);

        var request = ChannelRewardUpdateDiff.BuildUpdateRequest(record, remote, def);

        Assert.NotNull(request);
        Assert.True(request.IsEnabled);
        Assert.Null(request.Title);
        Assert.Null(request.Prompt);
        Assert.Null(request.MaxPerStream);
        Assert.Null(request.MaxPerUserPerStream);
    }

    [Fact]
    public void Название_Цвета_Сравнивается_С_Hex()
    {
        var record = Record();
        record.BackgroundColor = "Red";
        var def = Definition();
        var remote = Remote(backgroundColor: "#FF0000");

        Assert.Null(ChannelRewardUpdateDiff.BuildUpdateRequest(record, remote, def));
    }

    [Fact]
    public void Пустой_Prompt_Равен_Null()
    {
        var record = Record();
        record.Prompt = null;
        var remote = Remote(prompt: "");

        Assert.Null(ChannelRewardUpdateDiff.BuildUpdateRequest(record, remote, Definition()));
    }

    [Fact]
    public void Отличие_Цвета_Уходит_Hex()
    {
        var record = Record();
        record.BackgroundColor = "Red";
        var def = Definition();
        var remote = Remote(backgroundColor: "#00FF00");

        var request = ChannelRewardUpdateDiff.BuildUpdateRequest(record, remote, def);

        Assert.NotNull(request);
        Assert.Equal("#FF0000", request.BackgroundColor);
    }

    [Fact]
    public void Определение_Нормализует_Цвет_В_Hex()
    {
        var record = Record();
        record.BackgroundColor = "Red";

        var changed = ChannelRewardUpdateDiff.ApplyDefinitionMetadata(
            record,
            Definition(backgroundColor: "Red")
        );

        Assert.True(changed);
        Assert.Equal("#FF0000", record.BackgroundColor);
    }

    private static ChannelRewardRecord Record() =>
        new()
        {
            Id = Guid.NewGuid(),
            Title = "Награда",
            Cost = 100,
            IsEnabled = true,
            Prompt = "",
            BackgroundColor = "#FF0000",
            IsUserInputRequired = false,
            IsMaxPerStreamEnabled = false,
            MaxPerStream = null,
            IsMaxPerUserPerStreamEnabled = false,
            MaxPerUserPerStream = null,
            IsGlobalCooldownEnabled = false,
            GlobalCooldownSeconds = null,
            ShouldRedemptionsSkipRequestQueue = false,
            TwitchRewardId = "reward-1",
            RewardCode = "code",
        };

    private static RewardDefinitionSnapshot Definition(string backgroundColor = "#FF0000") =>
        new(
            Cost: 100,
            Title: "Награда",
            Prompt: "",
            BackgroundColor: backgroundColor,
            IsUserInputRequired: false,
            IsActive: true,
            RewardCode: "code"
        );

    private static TwitchLib.Api.Helix.Models.ChannelPoints.CustomReward Remote(
        bool isEnabled = true,
        string prompt = "",
        string backgroundColor = "#FF0000"
    ) =>
        TwitchLibModels.Create<TwitchLib.Api.Helix.Models.ChannelPoints.CustomReward>(
            ("Id", "reward-1"),
            ("Title", "Награда"),
            ("Prompt", prompt),
            ("Cost", 100),
            ("BackgroundColor", backgroundColor),
            ("IsEnabled", isEnabled),
            ("IsUserInputRequired", false),
            (
                "MaxPerStreamSetting",
                TwitchLibModels.Create<TwitchLib.Api.Helix.Models.ChannelPoints.MaxPerStreamSetting>(
                    ("IsEnabled", false),
                    ("MaxPerStream", 0)
                )
            ),
            (
                "MaxPerUserPerStreamSetting",
                TwitchLibModels.Create<TwitchLib.Api.Helix.Models.ChannelPoints.MaxPerUserPerStreamSetting>(
                    ("IsEnabled", false),
                    ("MaxPerUserPerStream", 0)
                )
            ),
            (
                "GlobalCooldownSetting",
                TwitchLibModels.Create<TwitchLib.Api.Helix.Models.ChannelPoints.GlobalCooldownSetting>(
                    ("IsEnabled", false),
                    ("GlobalCooldownSeconds", 0)
                )
            ),
            ("ShouldRedemptionsSkipQueue", false)
        );
}
