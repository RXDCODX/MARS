using System.Collections.Frozen;

namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Алиасы и нормализация ввода, портированные из старого монолита. Ключи
/// алиасов сверяются с именами, полученными из источника истины; отдельного
/// списка оригинальных персонажей здесь нет.
/// </summary>
internal static class TekkenAliases
{
    private static readonly KeyValuePair<string, string[]>[] CharacterNameAliases =
    [
        new("alisa", ["ali", "als"]),
        new("anna", ["ann", "annochka", "anya"]),
        new("armor king", ["armorking", "amk", "ak", "armor king", "armor"]),
        new("asuka", ["asu"]),
        new("bryan", ["bry", "brayn"]),
        new("claudio", ["cld", "cla"]),
        new("clive", ["rosfield", "clivers", "cliverosfield", "cliventura"]),
        new("devil jin", ["dj", "deviljin", "dvj", "devil jin", "devil"]),
        new("dragunov", ["drag", "sergei", "dragu"]),
        new("eddy", ["edd", "ed"]),
        new("feng", ["fen"]),
        new("hwoarang", ["hwo"]),
        new("jack-8", ["j8", "jack 8", "jack", "jack7", "j7"]),
        new("jin", ["jim"]),
        new("jun", [""]),
        new("kazuya", ["kaz", "kazze", "masku"]),
        new("king", ["kin"]),
        new("kuma", ["karhu", "bear"]),
        new("panda", []),
        new("lars", ["lar"]),
        new("law", ["marshall"]),
        new("lee", ["violet"]),
        new("leo", [""]),
        new("lili", ["lil"]),
        new("lidia", ["lid", "lidl", "lydia", "lydya"]),
        new("raven", ["masterraven", "mraven", "maven", "mrv", "mr", "master raven", "master"]),
        new("nina", ["nin"]),
        new("paul", [""]),
        new("shaheen", ["sha"]),
        new("steve", ["stv", "ste", "fox"]),
        new("yoshimitsu", ["yoshi", "manji", "yos"]),
        new("xiaoyu", ["xiao", "ling"]),
        new("zafina", ["zaffy", "zaf"]),
        new("fahkumram", ["fah", "fahkum", "fahk", "fak"]),
        new("leroy", ["ler"]),
        new("azucena", ["azu"]),
        new("victor", ["vic", "victorian", "viktoriues"]),
        new("reina", ["rheina"]),
        new("heihachi", ["hei", "hachi"]),
        new(
            "miary zo",
            [
                "miary zoo",
                "mara",
                "miara",
                "miary",
                "mimiry",
                "zo",
                "zozo",
                "zoo",
                "zooo",
                "masha",
                "marishka",
                "marima",
            ]
        ),
    ];

    private static readonly KeyValuePair<string, string>[] MoveInputReplacer =
    [
        new("cd+", "fnddf"),
        new("cd", "fnddf"),
        new("wr+", "fff"),
        new("wr", "fff"),
        new("hcb", "fdfddbb"),
        new("hcf", "bdbddff"),
        new("dp+", "fddf"),
        new("dp", "fddf"),
        new(" ", ""),
        new(",", ""),
        new("/", ""),
        new("d+", "d"),
        new("f+", "f"),
        new("u+", "u"),
        new("b+", "b"),
        new("n+", "n"),
        new("ws+", "ws"),
        new("fc+", "fc"),
        new("ra+", "ra"),
        new("rd+", "rd"),
        new("ss+", "ss"),
        new("(", ""),
        new(")", ""),
        new("*+", "*"),
        new("hold", "*"),
    ];

    private static readonly KeyValuePair<string, string>[] Stances =
    [
        new("bkp", "Backup"),
        new("sbt", "Boot"),
        new("dbt", "Dual Boot"),
        new("des", "Destructive Form"),
        new("nwg", "Naniwa Gusto"),
        new("lib", "Libertador"),
        new("sls", "Slither step"),
        new("swa", "Sway"),
        new("sne", "Snake eyes"),
        new("stb", "Starburst"),
        new("fly", "Fly"),
        new("mcr", "Mourning crow"),
        new("snk", "Sneak"),
        new("hsp", "Bananeira"),
        new("rlx", "Negativa"),
        new("md1", "Mandinga 1"),
        new("md2", "Mandinga 2"),
        new("knp", "Deceptive step"),
        new("stc", "Shiting Clouds"),
        new("rff", "Right stance"),
        new("lfs", "Left flamingo stance"),
        new("rfs", "Right flamingo stance"),
        new("gmc", "Gamma Charge"),
        new("gmh", "Gamma Howl"),
        new("sit", "Sitdown"),
        new("zen", "Zenshin"),
        new("gen", "Genjitsu"),
        new("izu", "Izumo"),
        new("mia", "Miare"),
        new("dvk", "Devil form"),
        new("jgr", "Jaguar Run"),
        new("jgs", "Jaguar step"),
        new("hbs", "Hunting bear"),
        new("rol", "Roll"),
        new("den", "Dynamic entry"),
        new("sen", "Silent entry / Sentai"),
        new("len", "Limited entry"),
        new("dss", "Dragon stance"),
        new("hms", "Hitman"),
        new("ms", "Mist step"),
        new("knk", "Jin Ji Du Li"),
        new("bok", "Fo Bu"),
        new("hrm", "Hermit"),
        new("dew", "Dew glide"),
        new("rab", "Feisty rabbit"),
        new("cs", "Comorant step"),
        new("dpd", "Deep Dive"),
        new("szn", "Soulzone"),
        new("uns", "Unsoku"),
        new("wds", "Wind step"),
        new("wgs", "Wind God Step"),
        new("wra", "Heavens wrath"),
        new("dck", "Duck"),
        new("exd", "Ducking In"),
        new("flk", "Flicker"),
        new("lnh", "Lionheart"),
        new("lwv", "ducking left"),
        new("rwv", "ducking right"),
        new("pab", "Peekaboo"),
        new("swy", "Swaying"),
        new("tfa", "Two faced"),
        new("iai", "Iai stance"),
        new("prf", "Perfumer"),
        new("aop", "Phoenix"),
        new("hyp", "Hypnotist"),
        new("dgf", "Dragonfly"),
        new("fle", "Flea"),
        new("ind", "Indian stance"),
        new("med", "Meditation"),
        new("kin", "KINCHO"),
        new("nss", "no sword stance"),
        new("bds", "Bad stomach"),
        new("mnt", "Mantis"),
        new("scr", "Scarecrow"),
        new("trt", "Tarantula"),
        new("cat", "Cat Stance"),
        new("wlf", "Stalking Wolf"),
        new("hae", "Heaven and Earth"),
        new("hrs", "Horse Stance"),
        new("war", "Warrior Instinct"),
        new("fuj", "Fujin"),
        new("rai", "Raijin"),
        new("gar", "Updraft"),
        new("wol", "Wings of Light"),
        new("phx", "Phoenix Shift"),
        new("tom", "Pleasure Time"),
        new("cjm", "Chaos Judgement"),
        new("ham", "Hammer Chance"),
        new("grf", "Garuda Force"),
        new("ram", "Rama Stance"),
        new("bad", "Bad Jaguar"),
        new("dmd", "Dark Magma Drive"),
        new("bao", "Baobab Mihira"),
        new("mor", "Morengy Miroso"),
        new("wal", "Mikisaka Malaky"),
    ];

    private static readonly FrozenDictionary<string, string> AliasToCanonical = BuildAliasIndex();

    public static string NormalizeName(string value) =>
        value.Trim().ToLowerInvariant().Replace('-', ' ');

    public static string ReplaceCommandCharacters(string command)
    {
        var result = command.ToLowerInvariant();

        foreach (var pair in MoveInputReplacer)
        {
            result = result.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
        }

        return result;
    }

    public static bool TryResolveAlias(string candidate, out string canonical) =>
        AliasToCanonical.TryGetValue(candidate, out canonical!);

    public static bool TryGetStance(string command, out string code, out string name)
    {
        foreach (var pair in Stances)
        {
            if (command.StartsWith(pair.Key, StringComparison.OrdinalIgnoreCase))
            {
                code = pair.Key;
                name = pair.Value;
                return true;
            }
        }

        code = string.Empty;
        name = string.Empty;
        return false;
    }

    private static FrozenDictionary<string, string> BuildAliasIndex()
    {
        var index = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in CharacterNameAliases)
        {
            var canonical = NormalizeName(pair.Key);

            foreach (var alias in pair.Value)
            {
                var normalizedAlias = NormalizeName(alias);

                if (normalizedAlias.Length > 0)
                {
                    index.TryAdd(normalizedAlias, canonical);
                }
            }
        }

        return index.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
