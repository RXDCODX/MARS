namespace MARS.MediaStorage.Tests;

public class MediaTranscodePathPolicyTests
{
    [Fact]
    public void GetTranscodedCachePath_ForSameSource_IsStable()
    {
        var source = Path.Combine("C:", "mars", "Alerts", "clip.webm");
        var root = Path.Combine("C:", "mars", "Alerts", "_converted");

        var first = MediaTranscodePathPolicy.GetTranscodedCachePath(source, root);
        var second = MediaTranscodePathPolicy.GetTranscodedCachePath(source, root);

        Assert.Equal(first, second);
    }

    [Fact]
    public void GetTranscodedCachePath_IsNotAdjacentToSource()
    {
        // Регрессия аудита №13: старый код писал foo.mp4 рядом с foo.webm и удалял
        // оригинал. Кэш обязан лежать в отдельной папке и не быть исходником.
        var source = Path.Combine("C:", "mars", "Alerts", "clip.webm");
        var root = Path.Combine("C:", "mars", "Alerts", "_converted");

        var cached = MediaTranscodePathPolicy.GetTranscodedCachePath(source, root);

        Assert.NotEqual(source, cached);
        Assert.Equal(".mp4", Path.GetExtension(cached));
        Assert.Equal(Path.GetFullPath(root), Path.GetFullPath(Path.GetDirectoryName(cached)!));
    }

    [Fact]
    public void GetTranscodedCachePath_ForDifferentSources_Differs()
    {
        var root = Path.Combine("C:", "mars", "_converted");

        var first = MediaTranscodePathPolicy.GetTranscodedCachePath(
            Path.Combine("C:", "mars", "a.webm"),
            root
        );
        var second = MediaTranscodePathPolicy.GetTranscodedCachePath(
            Path.Combine("C:", "mars", "b.webm"),
            root
        );

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void ShouldReuseCache_WhenCacheNewerThanSource_ReturnsTrue()
    {
        var sourceWriteUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var cacheWriteUtc = sourceWriteUtc.AddMinutes(1);

        var result = MediaTranscodePathPolicy.ShouldReuseCache(
            cacheExists: true,
            cacheWriteUtc,
            sourceWriteUtc
        );

        Assert.True(result);
    }

    [Fact]
    public void ShouldReuseCache_WhenCacheOlderThanSource_ReturnsFalse()
    {
        var sourceWriteUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var cacheWriteUtc = sourceWriteUtc.AddMinutes(-1);

        var result = MediaTranscodePathPolicy.ShouldReuseCache(
            cacheExists: true,
            cacheWriteUtc,
            sourceWriteUtc
        );

        Assert.False(result);
    }

    /// <summary>
    /// Бинд-маунт Docker Desktop теряет доли секунды при установке времени кэша:
    /// исходник остаётся с 16.857, кэш получает 16.000. Без допуска такой кэш
    /// считался устаревшим, и файл перекодировался на каждом проходе.
    /// </summary>
    [Fact]
    public void ShouldReuseCache_ToleratesSecondPrecisionLoss()
    {
        var sourceWriteUtc = new DateTime(2026, 1, 1, 0, 0, 16, 857, DateTimeKind.Utc);
        var cacheWriteUtc = new DateTime(2026, 1, 1, 0, 0, 16, DateTimeKind.Utc);

        var result = MediaTranscodePathPolicy.ShouldReuseCache(
            cacheExists: true,
            cacheWriteUtc,
            sourceWriteUtc
        );

        Assert.True(result);
    }

    [Fact]
    public void ShouldReuseCache_WhenCacheMissing_ReturnsFalse()
    {
        var result = MediaTranscodePathPolicy.ShouldReuseCache(
            cacheExists: false,
            new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        );

        Assert.False(result);
    }

    [Fact]
    public void GetTranscodeTempDirectory_IsHiddenFromIndexAndGit()
    {
        // Пока ffmpeg пишет файл, он не должен появляться в индексе хранилища,
        // в UI и в автокоммите git: каталог обязан быть скрытым сегментом.
        var convertedRoot = Path.Combine("C:", "mars", "Alerts", "_converted");

        var tempDirectory = MediaTranscodePathPolicy.GetTranscodeTempDirectory(convertedRoot);
        var relativeFile = Path.GetRelativePath("C:", Path.Combine(tempDirectory, "abc.mp4"))
            .Replace('\\', '/');

        Assert.Equal(Path.Combine(convertedRoot, ".tmp"), tempDirectory);
        Assert.False(MediaPath.IsVisibleRelativePath(relativeFile));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetMirroredWebRootPath_ReturnsPathOnlyInDevelopment(bool isDevelopment)
    {
        var mediaPath = Path.Combine("C:", "mars", "media", "Alerts", "clip.mp4");
        var webRoot = Path.Combine("C:", "mars", "wwwroot");

        var result = MediaTranscodePathPolicy.GetMirroredWebRootPath(
            mediaPath,
            webRoot,
            isDevelopment
        );

        if (isDevelopment)
        {
            Assert.NotNull(result);
            Assert.StartsWith(Path.GetFullPath(webRoot), Path.GetFullPath(result!));
        }
        else
        {
            Assert.Null(result);
        }
    }

    [Fact]
    public void GetMirroredWebRootPath_PreservesSubdirectories()
    {
        // Регрессия аудита: использовался Path.GetFileName, из-за чего файлы с
        // одинаковым именем из разных папок склеивались в один путь dev-копии.
        var webRoot = Path.Combine("C:", "mars", "wwwroot");
        var first = Path.Combine(webRoot, "Alerts", "random_meme", "videos", "file_103.mp4");
        var second = Path.Combine(webRoot, "Alerts", "zvik", "videos", "file_103.mp4");

        var firstResult = MediaTranscodePathPolicy.GetMirroredWebRootPath(first, webRoot, true);
        var secondResult = MediaTranscodePathPolicy.GetMirroredWebRootPath(second, webRoot, true);

        Assert.NotNull(firstResult);
        Assert.NotNull(secondResult);
        Assert.NotEqual(Path.GetFullPath(firstResult!), Path.GetFullPath(secondResult!));
        Assert.Contains(
            "random_meme",
            Path.GetFullPath(firstResult!),
            StringComparison.OrdinalIgnoreCase
        );
        Assert.Contains(
            "zvik",
            Path.GetFullPath(secondResult!),
            StringComparison.OrdinalIgnoreCase
        );
    }
}
