using MARS.Alerts.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.ChannelRewards;
using TwitchLib.Api.Helix.Models.ChannelPoints;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Запрос обновления награды в Twitch.
///
/// Очищенное локально описание хранится как null, но TwitchLib не отправляет
/// null-поля в JSON. Поэтому очистка должна уходить пустой строкой, иначе
/// Twitch сохранит старый текст и синхронизация будет повторять его вечно.
/// </summary>
public class ChannelRewardsSyncServiceTests
{
    [Fact]
    public void ClearedPromptIsSentAsEmptyString()
    {
        var record = Record(prompt: null);
        var remote = Remote(prompt: "старое описание");

        var request = ChannelRewardUpdateDiff.BuildUpdateRequest(record, remote, Definition());

        Assert.NotNull(request);
        Assert.Equal(string.Empty, request.Prompt);
        Assert.Null(request.Title);
        Assert.Null(request.Cost);
    }

    [Theory]
    [InlineData("описание", "описание")]
    [InlineData(null, null)]
    [InlineData(null, "")]
    [InlineData("", null)]
    public void SamePromptIsNotSent(string? localPrompt, string? remotePrompt)
    {
        var record = Record(prompt: localPrompt);
        var remote = Remote(prompt: remotePrompt);

        var request = ChannelRewardUpdateDiff.BuildUpdateRequest(record, remote, Definition());

        Assert.Null(request);
    }

    [Fact]
    public void DefinitionMetadataDoesNotOverwriteEditedMetadataOfExistingRecord()
    {
        var record = Record(prompt: null);
        record.Title = "правленое имя";
        record.BackgroundColor = "#112233";
        var def = new RewardDefinitionSnapshot(
            200,
            "награда из Alerts",
            "описание из Alerts",
            "#9146FF",
            true,
            true,
            "code-1"
        );

        var changed = ChannelRewardUpdateDiff.ApplyDefinitionMetadata(
            record,
            def,
            preserveMetadata: true
        );

        Assert.True(changed);
        Assert.Equal("правленое имя", record.Title);
        Assert.Null(record.Prompt);
        Assert.Equal("#112233", record.BackgroundColor);
        Assert.Equal(200, record.Cost);
        Assert.True(record.IsUserInputRequired);
    }

    private static ChannelRewardRecord Record(string? prompt) =>
        new()
        {
            Title = "награда",
            Prompt = prompt,
            Cost = 100,
            BackgroundColor = "#9146FF",
            IsEnabled = true,
            TwitchRewardId = "reward-1",
        };

    private static CustomReward Remote(string? prompt) =>
        TwitchLibModels.Create<CustomReward>(
            ("Title", "награда"),
            ("Prompt", prompt),
            ("Cost", 100),
            ("BackgroundColor", "#9146FF"),
            ("IsEnabled", true),
            ("IsUserInputRequired", false),
            ("ShouldRedemptionsSkipQueue", false),
            ("GlobalCooldownSetting", GlobalCooldown(false, 0)),
            ("MaxPerStreamSetting", MaxPerStream(false, 0)),
            ("MaxPerUserPerStreamSetting", MaxPerUserPerStream(false, 0))
        );

    private static RewardDefinitionSnapshot Definition() =>
        new(100, "награда", "подсказка", "#9146FF", false, true, "code-1");

    private static GlobalCooldownSetting GlobalCooldown(bool isEnabled, int seconds) =>
        TwitchLibModels.Create<GlobalCooldownSetting>(
            ("IsEnabled", isEnabled),
            ("GlobalCooldownSeconds", seconds)
        );

    private static MaxPerStreamSetting MaxPerStream(bool isEnabled, int maxPerStream) =>
        TwitchLibModels.Create<MaxPerStreamSetting>(
            ("IsEnabled", isEnabled),
            ("MaxPerStream", maxPerStream)
        );

    private static MaxPerUserPerStreamSetting MaxPerUserPerStream(
        bool isEnabled,
        int maxPerUserPerStream
    ) =>
        TwitchLibModels.Create<MaxPerUserPerStreamSetting>(
            ("IsEnabled", isEnabled),
            ("MaxPerUserPerStream", maxPerUserPerStream)
        );
}
