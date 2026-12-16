using MARS.Tekken.Application.Services;

namespace MARS.Tekken.Tests;

public sealed class TekkenIdTests
{
    [Fact]
    public void Normalize_RemovesSeparators()
    {
        Assert.Equal("2MB5qq2YQ7N8", TekkenId.Normalize(" 2MB5-qq2Y-Q7N8 "));
    }

    [Fact]
    public void Format_AddsDashes()
    {
        Assert.Equal("2MB5-qq2Y-Q7N8", TekkenId.Format("2MB5qq2YQ7N8"));
    }

    [Theory]
    [InlineData("2MB5qq2YQ7N8", true)]
    [InlineData("short", false)]
    [InlineData("2MB5qq2YQ7N!", false)]
    public void IsValid_ChecksLengthAndAlphabet(string value, bool expected)
    {
        Assert.Equal(expected, TekkenId.IsValid(value));
    }

    [Fact]
    public void Catalog_MapsKnownCharacterAndRank()
    {
        Assert.Equal("Kazuya Mishima", TekkenCatalog.CharacterName("chr_0008"));
        Assert.Equal("Tekken King", TekkenCatalog.RankName(25));
        Assert.Equal("Steam", TekkenCatalog.PlatformLabel(3));
    }
}
