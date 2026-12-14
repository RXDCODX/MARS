using MARS.Steam.Application.Services;

namespace MARS.Steam.Tests;

/// <summary>
/// Шаблон сообщения: пустые плейсхолдеры и опечатка в шаблоне не должны ломать
/// отправку.
/// </summary>
public sealed class SteamMessageFormatterTests
{
    private static readonly SteamMessageContext Full = new(
        "Counter-Strike 2",
        "730",
        "109775241234567890",
        "steam://joinlobby/730/109775241234567890/76561197960287930",
        "владелец",
        "3",
        "10",
        "открыто"
    );

    [Fact]
    public void DefaultTemplateContainsLink()
    {
        var text = SteamMessageFormatter.Format(null, Full);

        Assert.Contains("Counter-Strike 2", text, StringComparison.Ordinal);
        Assert.Contains(Full.Link, text, StringComparison.Ordinal);
    }

    [Fact]
    public void AllPlaceholdersAreSubstituted()
    {
        var text = SteamMessageFormatter.Format(
            "{game}|{appid}|{lobbyId}|{link}|{role}|{members}|{max}|{status}",
            Full
        );

        Assert.Equal(
            "Counter-Strike 2|730|109775241234567890|"
                + "steam://joinlobby/730/109775241234567890/76561197960287930"
                + "|владелец|3|10|открыто",
            text
        );
    }

    [Fact]
    public void UnknownPlaceholderBecomesEmptyString()
    {
        var text = SteamMessageFormatter.Format("{game}{unknown}{lobbyId}", Full);

        Assert.Equal("Counter-Strike 2109775241234567890", text);
    }

    [Fact]
    public void EmptyValuesKeepTemplateValid()
    {
        var empty = new SteamMessageContext(
            "730",
            "730",
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            "неизвестен"
        );

        var text = SteamMessageFormatter.Format("{role}|{members}/{max}|{status}", empty);

        Assert.Equal("|/|неизвестен", text);
    }

    [Fact]
    public void BlankTemplateFallsBackToDefault()
    {
        var text = SteamMessageFormatter.Format("   ", Full);

        Assert.Contains(Full.Link, text, StringComparison.Ordinal);
    }
}
