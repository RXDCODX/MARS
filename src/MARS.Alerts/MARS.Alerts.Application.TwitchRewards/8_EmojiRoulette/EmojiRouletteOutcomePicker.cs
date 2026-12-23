using MARS.Shared.Contracts.Alerts;
using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Чистая логика Эмодзи-рулетки: итог по броску и эмодзи по трём барабанам.
/// </summary>
public sealed class EmojiRouletteOutcomePicker
{
    private const int SameEmojiChancePercent = 15;
    private const int JackpotChancePercent = 3;
    private const int MaxMissAttempts = 50;

    /// <summary>
    /// Итог по броску 0..99: 15% три одинаковых, 3% джекпот, остальное промах.
    /// Значение вне диапазона считается промахом.
    /// </summary>
    public EmojiRouletteOutcome PickOutcome(int rollPercent)
    {
        if (rollPercent < 0 || rollPercent >= 100)
        {
            return EmojiRouletteOutcome.Miss;
        }

        if (rollPercent < SameEmojiChancePercent)
        {
            return EmojiRouletteOutcome.SameEmoji;
        }

        return rollPercent < SameEmojiChancePercent + JackpotChancePercent
            ? EmojiRouletteOutcome.Jackpot
            : EmojiRouletteOutcome.Miss;
    }

    /// <summary>
    /// Эмодзи семейства Kappa: имя начинается на «Kappa» в любом регистре или
    /// это «Keepo». Только начало имени: «KappaFace» тоже Kappa, а «NotKappa» нет.
    /// </summary>
    public bool IsKappaFamily(string name) =>
        !string.IsNullOrWhiteSpace(name)
        && (
            name.StartsWith("Kappa", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Keepo", StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>
    /// Три барабана для итога. Промах никогда не выглядит как выигрыш (все три
    /// одинаковые или все три Kappa), джекпот без Kappa в каталоге откатывается
    /// к промаху, а крошечный каталог не роняет ход.
    /// </summary>
    public List<EmojiRouletteSlot> PickSlots(
        EmojiRouletteOutcome outcome,
        IReadOnlyList<EmoteCatalogItemDto> catalog,
        Random random
    )
    {
        if (catalog.Count == 0)
        {
            return [];
        }

        var items = outcome switch
        {
            EmojiRouletteOutcome.SameEmoji => SameEmojiSlots(catalog, random),
            EmojiRouletteOutcome.Jackpot => JackpotSlots(catalog, random)
                ?? MissSlots(catalog, random),
            _ => MissSlots(catalog, random),
        };

        return items.Select(ToSlot).ToList();
    }

    private EmoteCatalogItemDto[] SameEmojiSlots(
        IReadOnlyList<EmoteCatalogItemDto> catalog,
        Random random
    )
    {
        // Kappa-эмодзи выглядят как джекпот: для «три одинаковых» берём что-то
        // другое, если каталог это позволяет.
        var pool = catalog.Where(item => !IsKappaFamily(item.Name)).ToList();
        if (pool.Count == 0)
        {
            pool = [.. catalog];
        }

        var item = Pick(pool, random);
        return [item, item, item];
    }

    private EmoteCatalogItemDto[]? JackpotSlots(
        IReadOnlyList<EmoteCatalogItemDto> catalog,
        Random random
    )
    {
        var kappas = catalog.Where(item => IsKappaFamily(item.Name)).ToList();
        return kappas.Count == 0
            ? null
            : [Pick(kappas, random), Pick(kappas, random), Pick(kappas, random)];
    }

    private EmoteCatalogItemDto[] MissSlots(
        IReadOnlyList<EmoteCatalogItemDto> catalog,
        Random random
    )
    {
        for (var attempt = 0; attempt < MaxMissAttempts; attempt++)
        {
            EmoteCatalogItemDto[] slots =
            [
                Pick(catalog, random),
                Pick(catalog, random),
                Pick(catalog, random),
            ];
            if (!IsAllSame(slots) && !IsAllKappa(slots))
            {
                return slots;
            }
        }

        return DeterministicMiss(catalog);
    }

    /// <summary>
    /// Запасной вариант для каталога, где случайный промах не находится: вторая
    /// ячейка берётся с другим именем, третья избегает трёх Kappa. Если каталог
    /// состоит из одного эмодзи, «не все одинаковые» невозможно — возвращается
    /// лучшее из возможного, без исключения.
    /// </summary>
    private EmoteCatalogItemDto[] DeterministicMiss(IReadOnlyList<EmoteCatalogItemDto> catalog)
    {
        var first = catalog[0];
        var second =
            catalog.FirstOrDefault(item =>
                !string.Equals(item.Name, first.Name, StringComparison.OrdinalIgnoreCase)
            ) ?? first;
        var third = first;

        if (IsKappaFamily(first.Name) && IsKappaFamily(second.Name))
        {
            third = catalog.FirstOrDefault(item => !IsKappaFamily(item.Name)) ?? first;
        }

        return [first, second, third];
    }

    private static bool IsAllSame(IReadOnlyList<EmoteCatalogItemDto> slots) =>
        slots.All(item =>
            string.Equals(item.Name, slots[0].Name, StringComparison.OrdinalIgnoreCase)
        );

    private bool IsAllKappa(IReadOnlyList<EmoteCatalogItemDto> slots) =>
        slots.All(item => IsKappaFamily(item.Name));

    private static EmoteCatalogItemDto Pick(
        IReadOnlyList<EmoteCatalogItemDto> catalog,
        Random random
    ) => catalog[random.Next(catalog.Count)];

    private static EmojiRouletteSlot ToSlot(EmoteCatalogItemDto item) =>
        new()
        {
            Provider = item.Provider,
            Scope = item.Scope,
            EmoteId = item.EmoteId,
            Name = item.Name,
        };
}
