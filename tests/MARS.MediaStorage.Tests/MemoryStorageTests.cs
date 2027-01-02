using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Хранилище в памяти и раздача файлов оверлею.
///
/// Хранилище статическое, поэтому тесты обязаны чистить его: иначе файлы одного
/// теста попадали бы в другой и счётчик использования уезжал бы вверх вместо
/// того, чтобы падать.
/// </summary>
/// <summary>
/// Хранилище в памяти статическое и общее для всего процесса, поэтому все
/// тесты, работающие с ним, обязаны идти в одной коллекции: иначе они идут
/// параллельно и видят файлы друг друга.
/// </summary>
[Collection("MemoryStorage")]
public sealed class MemoryStorageTests : IDisposable
{
    private static readonly byte[] Content = Encoding.UTF8.GetBytes("mars-memory-storage");

    private static readonly IServiceProvider MvcServices = CreateMvcServices();

    public void Dispose()
    {
        MemoryStorage.ClearStorage();
        MemoryStorage.Clock = TimeProvider.System;
    }

    /// <summary>
    /// MVC-результаты достают из запроса исполнители и логирование:
    /// FileStreamResult ищет IActionResultExecutor&lt;FileStreamResult&gt;,
    /// StatusCodeResult — ILoggerFactory. Контейнер собирается один раз,
    /// чтобы проверка не платила за MVC-регистрации в каждом тесте.
    /// </summary>
    private static IServiceProvider CreateMvcServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMvcCore();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task AddedFileBecomesReadableAndCounted()
    {
        await MemoryStorage.AddFileAsync("/alerts/alert.png", Content);

        Assert.True(MemoryStorage.FileExists("/alerts/alert.png"));
        Assert.Equal(1, MemoryStorage.FileCount);
        Assert.Equal((ulong)Content.Length, MemoryStorage.StorageSize);

        var (stream, contentType) = await MemoryStorage.GetFileStreamWithContentTypeAsync(
            "/alerts/alert.png"
        );
        Assert.Equal(Content, stream.ToArray());
        Assert.False(string.IsNullOrWhiteSpace(contentType));
    }

    /// <summary>
    /// Повторное добавление того же файла не заводит вторую запись, а увеличивает
    /// счётчик использования: оверлей может запросить один и тот же файл
    /// несколько раз, и содержимое не должно задваиваться.
    /// </summary>
    [Fact]
    public async Task RepeatedAddCountsUsageInsteadOfDuplicating()
    {
        await MemoryStorage.AddFileAsync("/alerts/alert.png", Content);
        var second = await MemoryStorage.AddFileAsync("/alerts/alert.png", Content);

        Assert.Equal(1, MemoryStorage.FileCount);
        Assert.Equal("/memory/alerts/alert.png", second);
        Assert.Equal((ulong)Content.Length, MemoryStorage.StorageSize);
    }

    /// <summary>
    /// После последнего потребителя файл не удаляется мгновенно: TTL даёт второму
    /// оверлею и перезагрузке страницы дочитать его.
    /// </summary>
    [Fact]
    public async Task ServedFileLivesUntilTtlAfterLastUse()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        MemoryStorage.Clock = clock;
        var ttl = TimeSpan.FromSeconds(30);
        var maxAge = TimeSpan.FromMinutes(10);

        await MemoryStorage.AddFileAsync("/alerts/alert.png", Content);
        await MemoryStorage.MarkServedAsync("/alerts/alert.png");

        Assert.Equal(0, await MemoryStorage.SweepExpiredAsync(clock.GetUtcNow(), ttl, maxAge));
        Assert.True(MemoryStorage.FileExists("/alerts/alert.png"));

        clock.Advance(ttl);

        Assert.Equal(1, await MemoryStorage.SweepExpiredAsync(clock.GetUtcNow(), ttl, maxAge));
        Assert.False(MemoryStorage.FileExists("/alerts/alert.png"));
    }

    /// <summary>
    /// Повторный запрос продлевает TTL: очередь и перезагрузка не должны
    /// оставлять второй запрос без файла.
    /// </summary>
    [Fact]
    public async Task RepeatedRequestExtendsTtl()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        MemoryStorage.Clock = clock;
        var ttl = TimeSpan.FromSeconds(30);
        var maxAge = TimeSpan.FromMinutes(10);

        await MemoryStorage.AddFileAsync("/alerts/alert.png", Content);
        await MemoryStorage.MarkServedAsync("/alerts/alert.png");

        clock.Advance(TimeSpan.FromSeconds(20));
        await MemoryStorage.MarkServedAsync("/alerts/alert.png");

        Assert.Equal(0, await MemoryStorage.SweepExpiredAsync(clock.GetUtcNow(), ttl, maxAge));

        clock.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(0, await MemoryStorage.SweepExpiredAsync(clock.GetUtcNow(), ttl, maxAge));

        clock.Advance(TimeSpan.FromSeconds(11));
        Assert.Equal(1, await MemoryStorage.SweepExpiredAsync(clock.GetUtcNow(), ttl, maxAge));
    }

    /// <summary>
    /// Файл, который никто не запросил (стрим выключен), не должен жить вечно:
    /// его убирает жёсткий предел.
    /// </summary>
    [Fact]
    public async Task UnrequestedFileIsRemovedByMaxAge()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        MemoryStorage.Clock = clock;
        var ttl = TimeSpan.FromSeconds(30);
        var maxAge = TimeSpan.FromMinutes(10);

        await MemoryStorage.AddFileAsync("/alerts/alert.png", Content);

        Assert.Equal(0, await MemoryStorage.SweepExpiredAsync(clock.GetUtcNow(), ttl, maxAge));

        clock.Advance(maxAge);

        Assert.Equal(1, await MemoryStorage.SweepExpiredAsync(clock.GetUtcNow(), ttl, maxAge));
    }

    [Fact]
    public async Task AllFileNamesAreListedAndCleared()
    {
        await MemoryStorage.AddFileAsync("/a.png", Content);
        await MemoryStorage.AddFileAsync("/b.png", Content);

        var names = await MemoryStorage.GetAllFileNamesAsync();

        Assert.Equal(["/a.png", "/b.png"], names.OrderBy(name => name));

        await MemoryStorage.ClearStorageAsync();
        Assert.Equal(0, MemoryStorage.FileCount);
    }

    [Fact]
    public async Task MissingFileIsReported()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            MemoryStorage.GetFileStreamWithContentTypeAsync("/нет.png")
        );
        Assert.False(MemoryStorage.FileExists("/нет.png"));
        Assert.False(MemoryStorage.FileExists("   "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyNameIsRejected(string? fileName)
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            MemoryStorage.AddFileAsync(fileName!, Content)
        );
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            MemoryStorage.DeleteFileAsync(fileName!)
        );
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            MemoryStorage.GetFileStreamWithContentTypeAsync(fileName!)
        );
    }

    /// <summary>
    /// Контроллер отдаёт файл и только отмечает использование: удаление
    /// откладывается до TTL, поэтому второй оверлей не получает 400.
    /// </summary>
    [Fact]
    public async Task OverlayEndpointServesAndMarksUsage()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        MemoryStorage.Clock = clock;
        await MemoryStorage.AddFileAsync("Alerts/alert.png", Content);
        var controller = new MemoryController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = MvcServices },
            },
        };

        await controller.Index("Alerts/alert.png");

        Assert.True(MemoryStorage.FileExists("Alerts/alert.png"));

        clock.Advance(TimeSpan.FromSeconds(30));
        await MemoryStorage.SweepExpiredAsync(
            clock.GetUtcNow(),
            TimeSpan.FromSeconds(30),
            TimeSpan.FromMinutes(10)
        );

        Assert.False(MemoryStorage.FileExists("Alerts/alert.png"));
    }

    [Fact]
    public async Task OverlayEndpointAnswersBadRequestForUnknownFile()
    {
        var controller = new MemoryController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = MvcServices },
            },
        };

        await controller.Index("нет-такого.png");

        Assert.Equal(StatusCodes.Status400BadRequest, controller.HttpContext.Response.StatusCode);
    }

    [Fact]
    public async Task OverlayEndpointServesFileWhenRouteStripsLeadingSlash()
    {
        // Регрессия: catch-all маршрут отдаёт имя без ведущего «/», а файл
        // сохранён как «/pyroalerts/...». Раньше это давало 400.
        await MemoryStorage.AddFileAsync("/pyroalerts/123-456.mp4", Content);
        var body = new MemoryStream();
        var httpContext = new DefaultHttpContext { RequestServices = MvcServices };
        httpContext.Response.Body = body;
        var controller = new MemoryController
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        await controller.Index("pyroalerts/123-456.mp4");

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal("video/mp4", httpContext.Response.ContentType);
        Assert.Equal(Content, body.ToArray());
    }

    [Fact]
    public async Task FileNameNormalizesLeadingSlashAcrossOperations()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        MemoryStorage.Clock = clock;
        await MemoryStorage.AddFileAsync("/alerts/alert.png", Content);

        Assert.True(MemoryStorage.FileExists("alerts/alert.png"));
        var (stream, _) = await MemoryStorage.GetFileStreamWithContentTypeAsync("alerts/alert.png");
        Assert.Equal(Content, stream.ToArray());

        await MemoryStorage.MarkServedAsync("alerts/alert.png");
        Assert.Equal(
            1,
            await MemoryStorage.SweepExpiredAsync(
                clock.GetUtcNow() + TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(30),
                TimeSpan.FromMinutes(10)
            )
        );

        await MemoryStorage.AddFileAsync("alerts/second.png", Content);
        Assert.True(MemoryStorage.FileExists("/alerts/second.png"));
        await MemoryStorage.DeleteFileAsync("/alerts/second.png");
        Assert.False(MemoryStorage.FileExists("alerts/second.png"));
        Assert.Equal(
            0,
            await MemoryStorage.SweepExpiredAsync(
                clock.GetUtcNow() + TimeSpan.FromHours(1),
                TimeSpan.FromSeconds(30),
                TimeSpan.FromMinutes(10)
            )
        );
    }

    [Fact]
    public async Task RepeatedAddWithDifferentLeadingSlashKeepsSingleEntry()
    {
        await MemoryStorage.AddFileAsync("/alerts/x.png", Content);
        var second = await MemoryStorage.AddFileAsync("alerts/x.png", Content);

        Assert.Equal(1, MemoryStorage.FileCount);
        Assert.Equal("/memory/alerts/x.png", second);
    }

    [Fact]
    public async Task AddWithoutLeadingSlashReturnsMemoryUrlWithSeparator()
    {
        var url = await MemoryStorage.AddFileAsync("pyroalerts/x.mp4", Content);

        Assert.Equal("/memory/pyroalerts/x.mp4", url);
    }

    [Theory]
    [InlineData("clip.mp4", "video/mp4")]
    [InlineData("image.png", "image/png")]
    [InlineData("sound.mp3", "audio/mpeg")]
    [InlineData("anim.gif", "image/gif")]
    [InlineData("sticker.tgs", "video/lottie+json")]
    public async Task StreamContentTypeIsValidMime(string fileName, string expected)
    {
        await MemoryStorage.AddFileAsync("/" + fileName, [1]);

        var (_, contentType) = await MemoryStorage.GetFileStreamWithContentTypeAsync(fileName);

        Assert.Equal(expected, contentType);
    }
}
