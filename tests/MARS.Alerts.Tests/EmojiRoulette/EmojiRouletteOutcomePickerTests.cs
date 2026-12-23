using MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;
using MARS.Shared.Contracts.Alerts;
using MARS.Twitch.Models;

namespace MARS.Alerts.Tests.EmojiRoulette;

/// <summary>
/// Веса итогов и эмодзи барабанов: границы 15%/3%, распознавание Kappa и
/// безопасные запасные варианты для крошечного каталога.
/// </summary>
public class EmojiRouletteOutcomePickerTests
{
    private static readonly IReadOnlyList<EmoteCatalogItemDto> Catalog =
    [
        Item("Kappa"),
        Item("Keepo"),
        Item("PogChamp"),
        Item("LUL"),
        Item("ResidentSleeper"),
    ];

    private readonly EmojiRouletteOutcomePicker _picker = new();

    [Theory]
    [InlineData(0, EmojiRouletteOutcome.SameEmoji)]
    [InlineData(14, EmojiRouletteOutcome.SameEmoji)]
    [InlineData(15, EmojiRouletteOutcome.Jackpot)]
    [InlineData(17, EmojiRouletteOutcome.Jackpot)]
    [InlineData(18, EmojiRouletteOutcome.Miss)]
    [InlineData(99, EmojiRouletteOutcome.Miss)]
    public void OutcomeWeightsMatchAgreedRules(int roll, EmojiRouletteOutcome expected)
    {
        Assert.Equal(expected, _picker.PickOutcome(roll));
    }

    [Theory]
    [InlineData("Kappa", true)]
    [InlineData("KappaPride", true)]
    [InlineData("KappaFace", true)]
    [InlineData("kappa", true)]
    [InlineData("Keepo", true)]
    [InlineData("keepo", true)]
    [InlineData("Kapp", false)]
    [InlineData("NotKappa", false)]
    [InlineData("", false)]
    public void KappaFamilyIsDetectedByPrefix(string name, bool expected)
    {
        Assert.Equal(expected, _picker.IsKappaFamily(name));
    }

    [Fact]
    public void SameEmojiSlotsAreIdentical()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var slots = _picker.PickSlots(
                EmojiRouletteOutcome.SameEmoji,
                Catalog,
                new Random(seed)
            );

            Assert.Equal(3, slots.Count);
            Assert.All(slots, slot => Assert.Equal(slots[0].Name, slot.Name, ignoreCase: true));
        }
    }

    /// <summary>
    /// «Три одинаковых» не показывает Kappa, если в каталоге есть другие эмодзи:
    /// иначе выигрыш выглядел бы джекпотом.
    /// </summary>
    [Fact]
    public void SameEmojiAvoidsKappaWhenPossible()
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var slots = _picker.PickSlots(
                EmojiRouletteOutcome.SameEmoji,
                Catalog,
                new Random(seed)
            );

            Assert.False(_picker.IsKappaFamily(slots[0].Name));
        }
    }

    [Fact]
    public void JackpotSlotsAreAllKappaFamily()
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var slots = _picker.PickSlots(EmojiRouletteOutcome.Jackpot, Catalog, new Random(seed));

            Assert.Equal(3, slots.Count);
            Assert.All(slots, slot => Assert.True(_picker.IsKappaFamily(slot.Name)));
        }
    }

    [Fact]
    public void MissIsNeverAllSameOrAllKappa()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var slots = _picker.PickSlots(EmojiRouletteOutcome.Miss, Catalog, new Random(seed));

            Assert.Equal(3, slots.Count);
            Assert.False(
                slots.All(slot =>
                    slot.Name.Equals(slots[0].Name, StringComparison.OrdinalIgnoreCase)
                )
            );
            Assert.False(slots.All(slot => _picker.IsKappaFamily(slot.Name)));
        }
    }

    [Fact]
    public void JackpotWithoutKappaCatalogFallsBackToMiss()
    {
        IReadOnlyList<EmoteCatalogItemDto> noKappas =
        [
            Item("PogChamp"),
            Item("LUL"),
            Item("Sadge"),
        ];

        var jackpot = _picker.PickSlots(EmojiRouletteOutcome.Jackpot, noKappas, new Random(7));
        var miss = _picker.PickSlots(EmojiRouletteOutcome.Miss, noKappas, new Random(7));

        Assert.Equal(miss.Select(slot => slot.Name), jackpot.Select(slot => slot.Name));
    }

    [Fact]
    public void TinyCatalogDoesNotThrow()
    {
        IReadOnlyList<EmoteCatalogItemDto> single = [Item("Kappa")];

        Assert.Equal(3, _picker.PickSlots(EmojiRouletteOutcome.Miss, single, new Random(1)).Count);
        Assert.Equal(
            3,
            _picker.PickSlots(EmojiRouletteOutcome.Jackpot, single, new Random(1)).Count
        );
        Assert.Empty(_picker.PickSlots(EmojiRouletteOutcome.Miss, [], new Random(1)));
    }

    private static EmoteCatalogItemDto Item(string name) =>
        new()
        {
            Provider = "twitch",
            Scope = "global",
            EmoteId = name,
            Name = name,
        };
}
