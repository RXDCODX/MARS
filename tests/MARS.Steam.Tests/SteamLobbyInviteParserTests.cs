using MARS.Steam.Infrastructure.Steam;

namespace MARS.Steam.Tests;

/// <summary>
/// Разбор приглашений из ЛС Steam: XML-тег и ссылка joinlobby, мусор
/// отбрасывается без исключений.
/// </summary>
public sealed class SteamLobbyInviteParserTests
{
    [Fact]
    public void InviteGameXmlIsParsed()
    {
        var parsed = SteamLobbyInviteParser.TryParseInviteGame(
            "[lobbyinvite appid=\"1778820\" lobbyid=\"109775241234567890\"]Приглашение[/lobbyinvite]",
            out var appId,
            out var lobbyId,
            out var owner
        );

        Assert.True(parsed);
        Assert.Equal(1778820, appId);
        Assert.Equal("109775241234567890", lobbyId);
        Assert.Null(owner);
    }

    [Fact]
    public void InviteGameXmlToleratesSpacesQuotesAndCase()
    {
        var parsed = SteamLobbyInviteParser.TryParseInviteGame(
            "[ LOBBYINVITE   APPID = '1778820'   LOBBYID = 109775241234567890 ]x[/LOBBYINVITE]",
            out var appId,
            out var lobbyId,
            out var owner
        );

        Assert.True(parsed);
        Assert.Equal(1778820, appId);
        Assert.Equal("109775241234567890", lobbyId);
        Assert.Null(owner);
    }

    [Theory]
    [InlineData("steam://joinlobby/730/55")]
    [InlineData("[lobbyinvite appid=\"730\" lobbyid=\"55\"]steam://joinlobby/730/55[/lobbyinvite]")]
    public void InviteGameAcceptsJoinLobbyLink(string text)
    {
        var parsed = SteamLobbyInviteParser.TryParseInviteGame(
            text,
            out var appId,
            out var lobbyId,
            out var owner
        );

        Assert.True(parsed);
        Assert.Equal(730, appId);
        Assert.Equal("55", lobbyId);
        Assert.Null(owner);
    }

    [Fact]
    public void InviteGameTakesOwnerFromJoinLobbyLink()
    {
        var parsed = SteamLobbyInviteParser.TryParseInviteGame(
            "[lobbyinvite appid=\"730\" lobbyid=\"55\"]"
                + "steam://joinlobby/730/55/76561197960287930[/lobbyinvite]",
            out var appId,
            out var lobbyId,
            out var owner
        );

        Assert.True(parsed);
        Assert.Equal(730, appId);
        Assert.Equal("55", lobbyId);
        Assert.Equal("76561197960287930", owner);
    }

    [Fact]
    public void ChatMessageAcceptsJoinLobbyLinkWithoutOwner()
    {
        var parsed = SteamLobbyInviteParser.TryParseChatMessage(
            "Заходи: steam://joinlobby/730/109775241234567890",
            out var appId,
            out var lobbyId,
            out var owner
        );

        Assert.True(parsed);
        Assert.Equal(730, appId);
        Assert.Equal("109775241234567890", lobbyId);
        Assert.Null(owner);
    }

    [Fact]
    public void ChatMessageAcceptsJoinLobbyLinkWithOwner()
    {
        var parsed = SteamLobbyInviteParser.TryParseChatMessage(
            "steam://joinlobby/730/55/76561197960287930",
            out var appId,
            out var lobbyId,
            out var owner
        );

        Assert.True(parsed);
        Assert.Equal(730, appId);
        Assert.Equal("55", lobbyId);
        Assert.Equal("76561197960287930", owner);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("просто сообщение")]
    [InlineData("[lobbyinvite appid=\"730\"][/lobbyinvite]")]
    [InlineData("[lobbyinvite lobbyid=\"55\"][/lobbyinvite]")]
    [InlineData("steam://joinlobby/abc/55")]
    [InlineData("steam://joinlobby/730/abc")]
    [InlineData("steam://joinlobby/730/55/notowner")]
    public void InviteGameGarbageIsRejected(string? text)
    {
        Assert.False(SteamLobbyInviteParser.TryParseInviteGame(text, out _, out _, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("просто сообщение")]
    [InlineData("steam://joinlobby/abc/55")]
    [InlineData("steam://joinlobby/730/")]
    public void ChatMessageWithoutValidLinkIsRejected(string? text)
    {
        Assert.False(SteamLobbyInviteParser.TryParseChatMessage(text, out _, out _, out _));
    }
}
