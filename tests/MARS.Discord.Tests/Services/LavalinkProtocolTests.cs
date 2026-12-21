using System.Text.Json;
using MARS.Discord.Infrastructure.Services.Lavalink;
using MARS.Shared.Constants.Discord;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Протокол Lavalink v4: сборка путей и JSON-тел запросов, разбор ответа
/// <c>loadtracks</c> и входящего <c>ready</c>.
///
/// Тесты фиксируют два решения протокола, на которых релей уже ломался:
/// channelId уходит строкой (требование узла 4.2+), а identifier экранируется
/// целиком, иначе <c>&amp;</c> и <c>?</c> из URL трека разрезают query.
/// Разбор ответа обязан возвращать <c>null</c> вместо исключения: плейлисты,
/// пустой поиск и мусор в сокете — штатные ответы узла.
/// </summary>
public class LavalinkProtocolTests
{
    [Fact]
    public void VoiceStatePayloadWithChannelSendsChannelIdAsString()
    {
        var payload = LavalinkProtocol.BuildVoiceStatePayload(
            "node-session",
            "token-1",
            "discord.gg",
            123456789012345678
        );

        using var document = JsonDocument.Parse(payload);
        var voice = document.RootElement.GetProperty("voice");

        Assert.Equal("node-session", voice.GetProperty("sessionId").GetString());
        Assert.Equal("token-1", voice.GetProperty("token").GetString());
        Assert.Equal("discord.gg", voice.GetProperty("endpoint").GetString());
        var channelId = voice.GetProperty("channelId");
        Assert.Equal(JsonValueKind.String, channelId.ValueKind);
        Assert.Equal("123456789012345678", channelId.GetString());
    }

    [Fact]
    public void VoiceStatePayloadWithoutChannelOmitsChannelId()
    {
        var payload = LavalinkProtocol.BuildVoiceStatePayload(
            "node-session",
            "token-1",
            "discord.gg",
            0
        );

        using var document = JsonDocument.Parse(payload);
        var voice = document.RootElement.GetProperty("voice");

        Assert.Equal("node-session", voice.GetProperty("sessionId").GetString());
        Assert.Equal("token-1", voice.GetProperty("token").GetString());
        Assert.Equal("discord.gg", voice.GetProperty("endpoint").GetString());
        Assert.False(voice.TryGetProperty("channelId", out _));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123")]
    [InlineData("https://example.com/песня с пробелом?x=1&y=2")]
    [InlineData("local:track name#fragment")]
    public void LoadTracksPathEscapesIdentifier(string identifier)
    {
        const string prefix = "v4/loadtracks?identifier=";

        var path = LavalinkProtocol.BuildLoadTracksPath(identifier);

        Assert.StartsWith(prefix, path, StringComparison.Ordinal);
        var encoded = path[prefix.Length..];
        Assert.Equal(identifier, Uri.UnescapeDataString(encoded));
        Assert.DoesNotContain(' ', encoded);
        Assert.DoesNotContain('&', encoded);
        Assert.DoesNotContain('?', encoded);
        Assert.DoesNotContain('#', encoded);
        Assert.True(encoded.All(char.IsAscii));
    }

    [Theory]
    [InlineData("node-session", 1L)]
    [InlineData("a-b-c", 42L)]
    [InlineData("session-x", 9223372036854775807L)]
    public void PlayerPathUsesNodeSessionAndGuild(string sessionId, long guildId)
    {
        Assert.Equal(
            $"v4/sessions/{sessionId}/players/{guildId}",
            LavalinkProtocol.BuildPlayerPath(sessionId, (ulong)guildId)
        );
    }

    [Fact]
    public void PlayPayloadCarriesEncodedTrackAndVolume()
    {
        var payload = LavalinkProtocol.BuildPlayPayload("encoded-track", 120);

        using var document = JsonDocument.Parse(payload);
        var track = document.RootElement.GetProperty("track");

        Assert.Equal("encoded-track", track.GetProperty("encoded").GetString());
        Assert.Equal(120, document.RootElement.GetProperty("volume").GetInt32());
    }

    [Fact]
    public void PlayPayloadDefaultsToProtocolVolume()
    {
        var payload = LavalinkProtocol.BuildPlayPayload("encoded-track");

        using var document = JsonDocument.Parse(payload);

        Assert.Equal(
            LavalinkProtocolConstants.DefaultVolume,
            document.RootElement.GetProperty("volume").GetInt32()
        );
    }

    [Fact]
    public void StopPayloadSendsNullEncodedTrack()
    {
        var payload = LavalinkProtocol.BuildStopPayload();

        using var document = JsonDocument.Parse(payload);
        var encoded = document.RootElement.GetProperty("track").GetProperty("encoded");

        Assert.Equal(JsonValueKind.Null, encoded.ValueKind);
    }

    [Theory]
    [InlineData("""{"op":"ready","sessionId":"x"}""", "ready")]
    [InlineData("""{"op":"event","type":"TrackEndEvent"}""", "event")]
    public void ReadOpReturnsOperationForJsonObject(string payload, string expected)
    {
        Assert.Equal(expected, LavalinkProtocol.ReadOp(payload));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"op":42}""")]
    public void ReadOpReturnsNullForNonOperationPayload(string payload)
    {
        Assert.Null(LavalinkProtocol.ReadOp(payload));
    }

    [Fact]
    public void ExtractEncodedTrackReturnsSingleTrack()
    {
        const string payload = """
            {"loadType":"track","data":{"encoded":"encoded-track","info":{"title":"x"}}}
            """;

        Assert.Equal("encoded-track", LavalinkProtocol.ExtractEncodedTrack(payload));
    }

    [Theory]
    [InlineData("""{"loadType":"empty","data":{}}""")]
    [InlineData("""{"loadType":"playlist","data":{"tracks":[{"encoded":"a"}]}}""")]
    [InlineData("""{"loadType":"search","data":[{"encoded":"a"}]}""")]
    [InlineData("""{"loadType":"error","data":{"message":"fail"}}""")]
    [InlineData("""{"loadType":"track","data":{}}""")]
    [InlineData("""{"loadType":"track"}""")]
    [InlineData("{}")]
    [InlineData("")]
    [InlineData("not json")]
    public void ExtractEncodedTrackReturnsNullWithoutSingleTrack(string payload)
    {
        Assert.Null(LavalinkProtocol.ExtractEncodedTrack(payload));
    }

    [Fact]
    public void TrackEndEventIsRead()
    {
        const string payload = """
            {"op":"event","type":"TrackEndEvent","guildId":"123456789012345678","track":{"encoded":"encoded-track","info":{"title":"x","identifier":"http://discord:8080/tts/audio/phrase-1"}},"reason":"finished"}
            """;

        var trackEnd = LavalinkProtocol.ReadTrackEndEvent(payload);

        Assert.NotNull(trackEnd);
        Assert.Equal(123456789012345678UL, trackEnd.GuildId);
        Assert.Equal("encoded-track", trackEnd.Encoded);
        Assert.Equal("finished", trackEnd.Reason);
        Assert.Equal("http://discord:8080/tts/audio/phrase-1", trackEnd.Identifier);
    }

    /// <summary>
    /// identifier читается и из <c>info.uri</c>: для HTTP-источника узел
    /// присылает оба поля, но опираться на одно из них нельзя.
    /// </summary>
    [Fact]
    public void TrackEndEventFallsBackToInfoUri()
    {
        const string payload = """
            {"op":"event","type":"TrackEndEvent","guildId":"42","track":{"info":{"uri":"http://discord:8080/tts/audio/phrase-2"}},"reason":"finished"}
            """;

        var trackEnd = LavalinkProtocol.ReadTrackEndEvent(payload);

        Assert.NotNull(trackEnd);
        Assert.Null(trackEnd.Encoded);
        Assert.Equal("http://discord:8080/tts/audio/phrase-2", trackEnd.Identifier);
    }

    /// <summary>
    /// guildId в Lavalink v4 приходит строкой, но числовой вид принимается
    /// тоже: от этого зависит, дождётся ли релей окончания своей фразы.
    /// </summary>
    [Fact]
    public void TrackEndEventAcceptsNumericGuildId()
    {
        const string payload = """
            {"op":"event","type":"TrackEndEvent","guildId":42,"reason":"STOPPED"}
            """;

        var trackEnd = LavalinkProtocol.ReadTrackEndEvent(payload);

        Assert.NotNull(trackEnd);
        Assert.Equal(42UL, trackEnd.GuildId);
        Assert.Null(trackEnd.Encoded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"op":"playerUpdate","type":"TrackEndEvent","guildId":"1"}""")]
    [InlineData("""{"op":"event","type":"TrackStartEvent","guildId":"1"}""")]
    [InlineData("""{"op":"event","type":"TrackEndEvent"}""")]
    [InlineData("""{"op":"event","type":"TrackEndEvent","guildId":null}""")]
    [InlineData("""{"op":"event","type":"TrackEndEvent","guildId":"0"}""")]
    [InlineData("""{"op":"event","type":"TrackEndEvent","guildId":"not-a-number"}""")]
    public void NonTrackEndOrMalformedMessageHasNoTrackEnd(string payload)
    {
        Assert.Null(LavalinkProtocol.ReadTrackEndEvent(payload));
    }

    [Fact]
    public void EventTypeIsRead()
    {
        const string payload = """
            {"op":"event","type":"TrackEndEvent","guildId":"1"}
            """;

        Assert.Equal("TrackEndEvent", LavalinkProtocol.ReadEventType(payload));
        Assert.Equal(
            "TrackStartEvent",
            LavalinkProtocol.ReadEventType(
                """{"op":"event","type":"TrackStartEvent","guildId":"1"}"""
            )
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"op":"ready","sessionId":"x"}""")]
    [InlineData("""{"op":"stats"}""")]
    [InlineData("""{"op":"event"}""")]
    [InlineData("""{"op":"event","type":42}""")]
    public void NonEventOrMalformedMessageHasNoEventType(string payload)
    {
        Assert.Null(LavalinkProtocol.ReadEventType(payload));
    }

    [Fact]
    public void ReadyMessageSessionIdIsRead()
    {
        const string payload = """
            {"op":"ready","sessionId":"node-session","resumed":false}
            """;

        Assert.Equal("node-session", LavalinkProtocol.ReadReadySessionId(payload));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"op":"ready"}""")]
    [InlineData("""{"op":"ready","sessionId":42}""")]
    [InlineData("""{"op":"playerUpdate","sessionId":"node-session"}""")]
    public void NonReadyOrMalformedMessageHasNoSessionId(string payload)
    {
        Assert.Null(LavalinkProtocol.ReadReadySessionId(payload));
    }
}
