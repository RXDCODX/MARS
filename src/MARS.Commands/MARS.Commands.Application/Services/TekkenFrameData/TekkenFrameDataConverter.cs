using MARS.Commands.Domain.Entities;

namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Преобразует сырые ответы Okizeme в сохраняемые сущности: нормализует
/// команды, разбирает notes/tags/стейты и склеивает дубли одинаковых команд.
/// </summary>
internal static class TekkenFrameDataConverter
{
    public static TekkenCharacter ToCharacter(TekkenFrameSourceCharacter source) =>
        new()
        {
            Slug = source.Slug.Trim().ToLowerInvariant(),
            Name = TekkenAliases.NormalizeName(source.Name),
            PageUrl = source.PageUrl,
            ImageUrl = source.ImageUrl,
        };

    public static IReadOnlyList<TekkenMove> ToMoves(
        string characterSlug,
        string? pageUrl,
        IReadOnlyList<TekkenFrameSourceMove> sourceMoves
    )
    {
        var parsed = new List<TekkenMove>();

        foreach (var source in sourceMoves)
        {
            if (string.IsNullOrWhiteSpace(source.Command))
            {
                continue;
            }

            var command = NormalizeCommand(source.Command);

            if (string.IsNullOrWhiteSpace(command))
            {
                continue;
            }

            var notes = BuildNotes(source);
            var move = new TekkenMove
            {
                CharacterSlug = characterSlug,
                Command = command,
                Name = TrimOrNull(source.Name),
                HitLevel = LowerOrNull(source.HitLevel),
                Damage = LowerOrNull(source.Damage),
                StartUpFrame = LowerOrNull(source.Startup),
                BlockFrame = LowerOrNull(source.Block),
                HitFrame = LowerOrNull(source.Hit),
                CounterHitFrame = LowerOrNull(source.Counter),
                Recovery = LowerOrNull(source.Recovery),
                VideoUrl = BuildVideoUrl(pageUrl, source.Command),
                Notes = notes.Length > 0 ? notes : null,
            };

            ParseMoveProperties(move, source.Tags);
            parsed.Add(move);
        }

        return Consolidate(parsed);
    }

    private static string NormalizeCommand(string command) =>
        command.Trim().ToLowerInvariant().Replace('.', ' ');

    private static string? LowerOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? BuildVideoUrl(string? pageUrl, string? sourceCommand)
    {
        if (string.IsNullOrWhiteSpace(pageUrl) || string.IsNullOrWhiteSpace(sourceCommand))
        {
            return null;
        }

        return $"{pageUrl}#{Uri.EscapeDataString(sourceCommand.Trim())}";
    }

    private static string[] BuildNotes(TekkenFrameSourceMove move)
    {
        var notes = new List<string>();

        if (!string.IsNullOrWhiteSpace(move.Notes))
        {
            foreach (var rawLine in move.Notes.Split('\n'))
            {
                var line = rawLine.TrimStart('*', ' ').Trim();

                if (line.Length > 0)
                {
                    notes.Add(line.ToLowerInvariant());
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(move.Transitions))
        {
            notes.Add($"transitions: {move.Transitions.Trim().ToLowerInvariant()}");
        }

        return [.. notes.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static void ParseMoveProperties(TekkenMove move, string? tags)
    {
        var notes = move.Notes is null ? string.Empty : string.Join(' ', move.Notes);
        var normalizedTags = tags?.ToLowerInvariant() ?? string.Empty;
        var combined = $"{notes} {normalizedTags}";
        var tagTokens = normalizedTags.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (combined.Contains("power crush", StringComparison.Ordinal) || HasTag(tagTokens, "pc"))
        {
            move.PowerCrush = true;
        }

        if (combined.Contains("heat burst", StringComparison.Ordinal) || HasTag(tagTokens, "hb"))
        {
            move.HeatBurst = true;
        }

        if (
            combined.Contains("heat engager", StringComparison.Ordinal)
            || tagTokens.Any(token => token.Equals("he", StringComparison.Ordinal))
        )
        {
            move.HeatEngage = true;
        }

        if (combined.Contains("heat smash", StringComparison.Ordinal) || HasTag(tagTokens, "hs"))
        {
            move.HeatSmash = true;
        }

        if (combined.Contains("tornado", StringComparison.Ordinal) || HasTag(tagTokens, "trn"))
        {
            move.Tornado = true;
        }

        if (combined.Contains("homing", StringComparison.Ordinal) || HasTag(tagTokens, "hom"))
        {
            move.Homing = true;
        }

        if (move.Command.StartsWith('h', StringComparison.OrdinalIgnoreCase))
        {
            move.RequiresHeat = true;
        }

        if (
            !string.IsNullOrWhiteSpace(move.HitLevel)
            && move.HitLevel.Contains('t', StringComparison.OrdinalIgnoreCase)
        )
        {
            move.Throw = true;
        }

        if (TekkenAliases.TryGetStance(move.Command, out var stanceCode, out var stanceName))
        {
            move.StanceCode = stanceCode;
            move.StanceName = stanceName;
        }
    }

    private static bool HasTag(string[] tags, string prefix) =>
        tags.Any(tag => tag.StartsWith(prefix, StringComparison.Ordinal));

    private static IReadOnlyList<TekkenMove> Consolidate(List<TekkenMove> moves)
    {
        var result = new List<TekkenMove>();

        foreach (var group in moves.GroupBy(move => move.Command, StringComparer.Ordinal))
        {
            var first = group.First();

            if (group.Count() == 1)
            {
                result.Add(first);
                continue;
            }

            var allNotes = group
                .SelectMany(move => move.Notes ?? [])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            result.Add(
                new TekkenMove
                {
                    CharacterSlug = first.CharacterSlug,
                    Command = first.Command,
                    Name = group.Select(move => move.Name).FirstOrDefault(v => v is not null),
                    HitLevel = group
                        .Select(move => move.HitLevel)
                        .FirstOrDefault(v => v is not null),
                    Damage = group.Select(move => move.Damage).FirstOrDefault(v => v is not null),
                    StartUpFrame = group
                        .Select(move => move.StartUpFrame)
                        .FirstOrDefault(v => v is not null),
                    BlockFrame = group
                        .Select(move => move.BlockFrame)
                        .FirstOrDefault(v => v is not null),
                    HitFrame = group
                        .Select(move => move.HitFrame)
                        .FirstOrDefault(v => v is not null),
                    CounterHitFrame = group
                        .Select(move => move.CounterHitFrame)
                        .FirstOrDefault(v => v is not null),
                    Recovery = group
                        .Select(move => move.Recovery)
                        .FirstOrDefault(v => v is not null),
                    VideoUrl = group
                        .Select(move => move.VideoUrl)
                        .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)),
                    Notes = allNotes.Length > 0 ? allNotes : null,
                    StanceCode = group
                        .Select(move => move.StanceCode)
                        .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)),
                    StanceName = group
                        .Select(move => move.StanceName)
                        .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)),
                    HeatEngage = group.Any(move => move.HeatEngage),
                    HeatSmash = group.Any(move => move.HeatSmash),
                    PowerCrush = group.Any(move => move.PowerCrush),
                    Throw = group.Any(move => move.Throw),
                    Homing = group.Any(move => move.Homing),
                    Tornado = group.Any(move => move.Tornado),
                    HeatBurst = group.Any(move => move.HeatBurst),
                    RequiresHeat = group.Any(move => move.RequiresHeat),
                }
            );
        }

        return result;
    }
}
