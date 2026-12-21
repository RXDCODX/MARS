using MARS.Shared.Constants.SoundRequest;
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
            expectedMb * YouTubeCacheOptionsConstants.Megabyte,
            YouTubeCacheOptions.ResolveMaxBytes(raw, YouTubeCacheOptionsConstants.DefaultDbSizeMb)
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
            YouTubeCacheOptionsConstants.DefaultDbSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            invalid.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultRamSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            invalid.ResolveRamMaxBytes()
        );

        var valid = new YouTubeCacheOptions { DbSizeMb = "10", RamSizeMb = "20" };
        Assert.Empty(valid.GetLimitWarnings());
        Assert.Equal(10 * YouTubeCacheOptionsConstants.Megabyte, valid.ResolveDbMaxBytes());
        Assert.Equal(20 * YouTubeCacheOptionsConstants.Megabyte, valid.ResolveRamMaxBytes());

        var emptyExplicit = new YouTubeCacheOptions { DbSizeMb = "", RamSizeMb = " " };
        var emptyWarnings = emptyExplicit.GetLimitWarnings();
        Assert.Equal(2, emptyWarnings.Count);
        Assert.Contains(
            emptyWarnings,
            warning => warning.Contains("DbSizeMb", StringComparison.Ordinal)
        );
        Assert.Contains(
            emptyWarnings,
            warning => warning.Contains("RamSizeMb", StringComparison.Ordinal)
        );
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultDbSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            emptyExplicit.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultRamSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            emptyExplicit.ResolveRamMaxBytes()
        );
    }

    [Fact]
    public void MissingKeysUseDefaultsWithoutWarnings()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["YouTubeCache:RetryCount"] = "0" }
            )
            .Build();

        var options = configuration
            .GetSection(YouTubeCacheOptionsConstants.SectionName)
            .Get<YouTubeCacheOptions>();

        Assert.NotNull(options);
        Assert.Empty(options.GetLimitWarnings());
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultDbSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            options.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultRamSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            options.ResolveRamMaxBytes()
        );
    }

    [Fact]
    public void ExplicitEmptyValuesBindAndWarn()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["YouTubeCache:DbSizeMb"] = "",
                    ["YouTubeCache:RamSizeMb"] = "",
                }
            )
            .Build();

        var options = configuration
            .GetSection(YouTubeCacheOptionsConstants.SectionName)
            .Get<YouTubeCacheOptions>();

        Assert.NotNull(options);
        Assert.Equal(string.Empty, options.DbSizeMb);
        Assert.Equal(string.Empty, options.RamSizeMb);
        Assert.Equal(2, options.GetLimitWarnings().Count);
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultDbSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            options.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultRamSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            options.ResolveRamMaxBytes()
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
            .GetSection(YouTubeCacheOptionsConstants.SectionName)
            .Get<YouTubeCacheOptions>();

        Assert.NotNull(options);
        Assert.Equal("not-a-number", options.DbSizeMb);
        Assert.Equal("-1", options.RamSizeMb);
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultDbSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            options.ResolveDbMaxBytes()
        );
        Assert.Equal(
            YouTubeCacheOptionsConstants.DefaultRamSizeMb * YouTubeCacheOptionsConstants.Megabyte,
            options.ResolveRamMaxBytes()
        );
        Assert.Equal(2, options.GetLimitWarnings().Count);
    }
}
