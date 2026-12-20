using MARS.SoundRequest.Application.YouTubeCache;
using Microsoft.Extensions.Configuration;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeCacheOptionsTests
{
    [Theory]
    [InlineData("0", 4096)]
    [InlineData("-5", 4096)]
    [InlineData("abc", 4096)]
    [InlineData("999999999999999999", 4096)]
    [InlineData("", 4096)]
    [InlineData("10", 10)]
    public void ResolveMaxBytesFallsBackToDefaultForInvalidValues(string raw, int expectedMb)
    {
        Assert.Equal(
            expectedMb * YouTubeCacheOptions.Megabyte,
            YouTubeCacheOptions.ResolveMaxBytes(raw, YouTubeCacheOptions.DefaultDbSizeMb)
        );
    }

    [Fact]
    public void LimitWarningsOnlyReportInvalidExplicitValues()
    {
        var invalid = new YouTubeCacheOptions { DbSizeMb = "0", RamSizeMb = "abc" };
        var warnings = invalid.GetLimitWarnings();

        Assert.Equal(2, warnings.Count);
        Assert.Contains(
            warnings,
            warning => warning.Contains("DbSizeMb", StringComparison.Ordinal)
        );
        Assert.Contains(
            warnings,
            warning => warning.Contains("RamSizeMb", StringComparison.Ordinal)
        );
        Assert.Equal(
            YouTubeCacheOptions.DefaultDbSizeMb * YouTubeCacheOptions.Megabyte,
            invalid.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptions.DefaultRamSizeMb * YouTubeCacheOptions.Megabyte,
            invalid.ResolveRamMaxBytes()
        );

        var valid = new YouTubeCacheOptions { DbSizeMb = "10", RamSizeMb = "20" };
        Assert.Empty(valid.GetLimitWarnings());
        Assert.Equal(10 * YouTubeCacheOptions.Megabyte, valid.ResolveDbMaxBytes());
        Assert.Equal(20 * YouTubeCacheOptions.Megabyte, valid.ResolveRamMaxBytes());

        var unset = new YouTubeCacheOptions { DbSizeMb = "", RamSizeMb = " " };
        Assert.Empty(unset.GetLimitWarnings());
        Assert.Equal(
            YouTubeCacheOptions.DefaultDbSizeMb * YouTubeCacheOptions.Megabyte,
            unset.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptions.DefaultRamSizeMb * YouTubeCacheOptions.Megabyte,
            unset.ResolveRamMaxBytes()
        );
    }

    [Fact]
    public void NonNumericValuesBindWithoutThrowing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["YouTubeCache:DbSizeMb"] = "not-a-number",
                    ["YouTubeCache:RamSizeMb"] = "-1",
                }
            )
            .Build();

        var options = configuration
            .GetSection(YouTubeCacheOptions.SectionName)
            .Get<YouTubeCacheOptions>();

        Assert.NotNull(options);
        Assert.Equal("not-a-number", options.DbSizeMb);
        Assert.Equal("-1", options.RamSizeMb);
        Assert.Equal(
            YouTubeCacheOptions.DefaultDbSizeMb * YouTubeCacheOptions.Megabyte,
            options.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptions.DefaultRamSizeMb * YouTubeCacheOptions.Megabyte,
            options.ResolveRamMaxBytes()
        );
        Assert.Equal(2, options.GetLimitWarnings().Count);
    }
}
