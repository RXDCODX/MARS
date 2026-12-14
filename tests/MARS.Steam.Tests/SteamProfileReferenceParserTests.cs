using MARS.Steam.Application.Services;

namespace MARS.Steam.Tests;

/// <summary>
/// Разбор всех видов ссылок на профиль: сеть не нужна, поэтому проверяется
/// каждый вид и каждый отказ.
/// </summary>
public sealed class SteamProfileReferenceParserTests
{
    private const string SteamId = "76561197960287930";

    [Theory]
    [InlineData(SteamId)]
    [InlineData("https://steamcommunity.com/profiles/76561197960287930")]
    [InlineData("https://steamcommunity.com/profiles/76561197960287930/")]
    [InlineData("http://steamcommunity.com/profiles/76561197960287930/games/?tab=all")]
    [InlineData("steamcommunity.com/profiles/76561197960287930")]
    [InlineData("https://steamdb.info/profiles/76561197960287930/")]
    [InlineData(" 76561197960287930 ")]
    public void NumericSteamIdIsResolvedWithoutNetwork(string input)
    {
        Assert.True(SteamProfileReferenceParser.TryParse(input, out var reference));

        Assert.Equal(SteamProfileReferenceKind.SteamId64, reference.Kind);
        Assert.Equal(SteamId, reference.Value);
    }

    [Theory]
    [InlineData("https://steamcommunity.com/id/RXDCODX")]
    [InlineData("https://steamcommunity.com/id/RXDCODX/")]
    [InlineData("steamcommunity.com/id/rocket_man-1")]
    [InlineData("https://steamcommunity.com/ru/id/RXDCODX")]
    public void VanityNameIsExtractedForLookup(string input)
    {
        Assert.True(SteamProfileReferenceParser.TryParse(input, out var reference));

        Assert.Equal(SteamProfileReferenceKind.VanityUrl, reference.Kind);
        Assert.False(string.IsNullOrWhiteSpace(reference.Value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("7656119796028793")]
    [InlineData("account-id")]
    [InlineData("https://steamcommunity.com/groups/somegroup")]
    [InlineData("https://example.com/profiles/76561197960287930")]
    public void InvalidInputIsRejected(string? input)
    {
        Assert.False(SteamProfileReferenceParser.TryParse(input, out _));
    }
}
