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
    public void InviteGameIgnoresOwnerFromMismatchedJoinLobbyLink()
    {
        var wrongLobby = SteamLobbyInviteParser.TryParseInviteGame(
            "[lobbyinvite appid=\"730\" lobbyid=\"55\"]"
                + "steam://joinlobby/730/56/76561197960287930[/lobbyinvite]",
            out var appId,
            out var lobbyId,
            out var owner
        );

        Assert.True(wrongLobby);
        Assert.Equal(730, appId);
        Assert.Equal("55", lobbyId);
        Assert.Null(owner);

        var wrongApp = SteamLobbyInviteParser.TryParseInviteGame(
            "[lobbyinvite appid=\"730\" lobbyid=\"55\"]"
                + "steam://joinlobby/731/55/76561197960287930[/lobbyinvite]",
            out _,
            out _,
            out owner
        );

        Assert.True(wrongApp);
        Assert.Null(owner);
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
    [InlineData("+connect_lobby 55", "55")]
    [InlineData("  +connect_lobby   109775241234567890  ", "109775241234567890")]
    [InlineData("+foo 1 +CONNECT_LOBBY\t55 +bar baz", "55")]
    [InlineData("+connect_lobby 55 +connect_lobby 66", "55")]
    public void ConnectStringLobbyArgumentIsParsed(string connectString, string expectedLobby)
    {
        var parsed = SteamLobbyInviteParser.TryParseConnectString(connectString, out var lobbyId);

        Assert.True(parsed);
        Assert.Equal(expectedLobby, lobbyId);
    }

    [Theory]
    [InlineData("steam://joinlobby/730/55")]
    [InlineData("prefix steam://joinlobby/730/55?x=1")]
    public void ConnectStringJoinLobbyLinkIsParsed(string connectString)
    {
        var parsed = SteamLobbyInviteParser.TryParseConnectString(connectString, out var lobbyId);

        Assert.True(parsed);
        Assert.Equal("55", lobbyId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("просто строка")]
    [InlineData("+connect_lobby")]
    [InlineData("+connect_lobby abc")]
    [InlineData("+connect_lobby 0")]
    [InlineData("+connect_lobby 000")]
    [InlineData("+connect_lobby 123456789012345678901")]
    [InlineData("+connect_lobby 55abc")]
    [InlineData("+connect_lobby55")]
    [InlineData("steam://joinlobby/abc/55")]
    [InlineData("steam://joinlobby/730/0")]
    public void ConnectStringGarbageOrInvalidLobbyIsRejected(string? connectString)
    {
        Assert.False(SteamLobbyInviteParser.TryParseConnectString(connectString, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("просто сообщение")]
    [InlineData("[lobbyinvite appid=\"730\"][/lobbyinvite]")]
    [InlineData("[lobbyinvite lobbyid=\"55\"][/lobbyinvite]")]
    [InlineData("[lobbyinvite appid=\"0\" lobbyid=\"55\"][/lobbyinvite]")]
    [InlineData("[lobbyinvite appid=\"730\" lobbyid=\"0\"][/lobbyinvite]")]
    [InlineData("[lobbyinvite appid=\"730\" lobbyid=\"000\"][/lobbyinvite]")]
    [InlineData("[lobbyinvite appid=\"12345678901\" lobbyid=\"55\"][/lobbyinvite]")]
    [InlineData("[lobbyinvite appid=\"730\" lobbyid=\"123456789012345678901\"][/lobbyinvite]")]
    [InlineData("steam://joinlobby/abc/55")]
    [InlineData("steam://joinlobby/0/55")]
    [InlineData("steam://joinlobby/730/0")]
    [InlineData("steam://joinlobby/730/123456789012345678901")]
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
    [InlineData("steam://joinlobby/0/55")]
    [InlineData("steam://joinlobby/730/0")]
    [InlineData("steam://joinlobby/730/")]
    [InlineData("steam://joinlobby/730/123456789012345678901")]
    [InlineData("steam://joinlobby/12345678901/55")]
    public void ChatMessageWithoutValidLinkIsRejected(string? text)
    {
        Assert.False(SteamLobbyInviteParser.TryParseChatMessage(text, out _, out _, out _));
    }
}
