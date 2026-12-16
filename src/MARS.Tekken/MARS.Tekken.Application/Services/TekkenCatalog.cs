namespace MARS.Tekken.Application.Services;

/// <summary>Названия персонажей, рангов и платформ из мастер-данных Tekken 8.</summary>
public static class TekkenCatalog
{
    private static readonly Dictionary<string, string> Characters = new(StringComparer.Ordinal)
    {
        ["chr_0000"] = "Paul Phoenix",
        ["chr_0001"] = "Marshall Law",
        ["chr_0002"] = "King",
        ["chr_0003"] = "Yoshimitsu",
        ["chr_0004"] = "Hwoarang",
        ["chr_0005"] = "Ling Xiaoyu",
        ["chr_0006"] = "Jin Kazama",
        ["chr_0007"] = "Bryan Fury",
        ["chr_0008"] = "Kazuya Mishima",
        ["chr_0009"] = "Steve Fox",
        ["chr_0010"] = "Jack-8",
        ["chr_0011"] = "Asuka Kazama",
        ["chr_0012"] = "Devil Jin",
        ["chr_0013"] = "Feng Wei",
        ["chr_0014"] = "Lili",
        ["chr_0015"] = "Sergei Dragunov",
        ["chr_0016"] = "Leo",
        ["chr_0017"] = "Lars Alexandersson",
        ["chr_0018"] = "Alisa Bosconovitch",
        ["chr_0019"] = "Claudio Serafino",
        ["chr_0020"] = "Shaheen",
        ["chr_0021"] = "Nina Williams",
        ["chr_0022"] = "Lee Chaolan",
        ["chr_0023"] = "Kuma",
        ["chr_0024"] = "Panda",
        ["chr_0028"] = "Zafina",
        ["chr_0029"] = "Leroy Smith",
        ["chr_0032"] = "Jun Kazama",
        ["chr_0033"] = "Reina",
        ["chr_0034"] = "Azucena Milagros Ortiz Castillo",
        ["chr_0035"] = "Victor Chevalier",
        ["chr_0036"] = "Raven",
        ["chr_0037"] = "Azazel",
        ["chr_0038"] = "Eddy Gordo",
        ["chr_0039"] = "Lidia Sobieska",
        ["chr_0040"] = "Heihachi Mishima",
        ["chr_0041"] = "Clive Rosfield",
        ["chr_0042"] = "Anna Williams",
        ["chr_0043"] = "Fahkumram",
        ["chr_0044"] = "Armor King",
        ["chr_0045"] = "Miary Zo",
        ["chr_0046"] = "Kunimitsu",
        ["chr_0047"] = "Bob",
        ["chr_0048"] = "Roger Jr.",
    };

    private static readonly Dictionary<int, string> Ranks = new()
    {
        [0] = "Beginner",
        [1] = "1st dan",
        [2] = "2nd dan",
        [3] = "Fighter",
        [4] = "Strategist",
        [5] = "Combatant",
        [6] = "Brawler",
        [7] = "Ranger",
        [8] = "Cavalry",
        [9] = "Warrior",
        [10] = "Assailant",
        [11] = "Dominator",
        [12] = "Vanquisher",
        [13] = "Destroyer",
        [14] = "Eliminator",
        [15] = "Garyu",
        [16] = "Shinryu",
        [17] = "Tenryu",
        [18] = "Mighty Ruler",
        [19] = "Flame Ruler",
        [20] = "Battle Ruler",
        [21] = "Fujin",
        [22] = "Raijin",
        [23] = "Kishin",
        [24] = "Bushin",
        [25] = "Tekken King",
        [26] = "Tekken Emperor",
        [27] = "Tekken God",
        [28] = "Tekken God Supreme",
        [29] = "God of Destruction",
        [30] = "God of Destruction I",
        [31] = "God of Destruction II",
        [32] = "God of Destruction III",
        [33] = "God of Destruction IV",
        [34] = "God of Destruction V",
        [35] = "God of Destruction VI",
        [36] = "God of Destruction VII",
        [37] = "God of Destruction ∞",
    };

    public static string? CharacterName(string? charaId) =>
        charaId is not null && Characters.TryGetValue(charaId, out var name) ? name : null;

    public static string? RankName(int? rank) =>
        rank is not null && Ranks.TryGetValue(rank.Value, out var name) ? name : null;

    public static string PlatformLabel(int platform) =>
        platform switch
        {
            3 => "Steam",
            8 => "PlayStation",
            9 => "Xbox",
            _ => $"Платформа {platform}",
        };
}
