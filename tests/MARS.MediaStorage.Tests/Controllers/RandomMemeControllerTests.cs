using MARS.MediaStorage.Api.Rest.Models;
using MARS.MediaStorage.Application.Storage;
using MARS.MediaStorage.Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.MediaStorage.Tests.Controllers;

public class RandomMemeControllerTests : IDisposable
{
    private readonly string _webRoot = Path.Combine(
        Path.GetTempPath(),
        "mars-random-meme-file",
        Guid.NewGuid().ToString("N")
    );

    public void Dispose()
    {
        if (Directory.Exists(_webRoot))
        {
            Directory.Delete(_webRoot, true);
        }
    }

    [Theory]
    [InlineData("Alerts/random_meme/videos/file_2789.mp4")]
    [InlineData("/Alerts/random_meme/videos/file_2789.mp4")]
    [InlineData("videos/file_2789.mp4")]
    public async Task GetMemeFile_ResolvesBothPathFormsAndServesInline(string filePath)
    {
        var expectedFullPath = Path.Combine(
            _webRoot,
            "Alerts",
            "random_meme",
            "videos",
            "file_2789.mp4"
        );
        Directory.CreateDirectory(Path.GetDirectoryName(expectedFullPath)!);
        await File.WriteAllTextAsync(
            expectedFullPath,
            "video",
            TestContext.Current.CancellationToken
        );

        var orderId = Guid.NewGuid();
        var memeService = new Mock<IRandomMemeService>();
        memeService
            .Setup(service => service.GetMemeOrderByIdAsync(orderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new MemeOrder
                {
                    Id = orderId,
                    FilePath = filePath,
                    MemeTypeId = 1,
                    Order = 1,
                }
            );
        memeService
            .Setup(service => service.GetMemeTypeByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new MemeType
                {
                    Id = 1,
                    Name = "random_meme",
                    FolderPath = "Alerts/random_meme",
                }
            );

        var storage = new Mock<IMediaStorageService>();
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            storage.Object,
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );

        var result = await controller.GetMemeFile(orderId, TestContext.Current.CancellationToken);

        var file = Assert.IsType<PhysicalFileResult>(result);
        Assert.Equal(Path.GetFullPath(expectedFullPath), file.FileName);
        Assert.Equal("video/mp4", file.ContentType);
        Assert.True(file.EnableRangeProcessing);
        Assert.True(string.IsNullOrEmpty(file.FileDownloadName));
        storage.Verify(
            service =>
                service.MarkDownloadedAsync(
                    "Alerts/random_meme/videos/file_2789.mp4",
                    TestContext.Current.CancellationToken
                ),
            Times.Once
        );
    }

    [Theory]
    [InlineData("../../../appsettings.json")]
    [InlineData("..\\..\\..\\appsettings.json")]
    [InlineData("Alerts/../../x.mp4")]
    [InlineData("Alerts\\..\\..\\x.mp4")]
    [InlineData("C:\\Windows\\system32\\x.mp4")]
    [InlineData("C:/Windows/system32/x.mp4")]
    [InlineData("\\\\server\\share\\x.mp4")]
    [InlineData("/../appsettings.json")]
    public async Task GetMemeFile_RejectsUnsafePaths(string filePath)
    {
        var orderId = Guid.NewGuid();
        var memeService = new Mock<IRandomMemeService>();
        memeService
            .Setup(service => service.GetMemeOrderByIdAsync(orderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new MemeOrder
                {
                    Id = orderId,
                    FilePath = filePath,
                    MemeTypeId = 1,
                    Order = 1,
                }
            );
        memeService
            .Setup(service => service.GetMemeTypeByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new MemeType
                {
                    Id = 1,
                    Name = "random_meme",
                    FolderPath = "Alerts/random_meme",
                }
            );

        var storage = new Mock<IMediaStorageService>();
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            storage.Object,
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );

        var result = await controller.GetMemeFile(orderId, TestContext.Current.CancellationToken);

        Assert.IsType<NotFoundObjectResult>(result);
        storage.Verify(
            service =>
                service.MarkDownloadedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task GetRandomMemeFile_RejectsUnsafePath()
    {
        var memeService = new Mock<IRandomMemeService>();
        memeService
            .Setup(service => service.GetRandomMemeAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new MemeOrder
                {
                    Id = Guid.NewGuid(),
                    FilePath = "../../../appsettings.json",
                    MemeTypeId = 1,
                    Order = 1,
                }
            );
        memeService
            .Setup(service => service.GetMemeTypeByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new MemeType
                {
                    Id = 1,
                    Name = "random_meme",
                    FolderPath = "Alerts/random_meme",
                }
            );

        var storage = new Mock<IMediaStorageService>();
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            storage.Object,
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );

        var result = await controller.GetRandomMemeFile(
            null,
            TestContext.Current.CancellationToken
        );

        Assert.IsType<NotFoundObjectResult>(result);
        storage.Verify(
            service =>
                service.MarkDownloadedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData("../../../appsettings.json")]
    [InlineData("Alerts\\..\\..\\x.mp4")]
    [InlineData("C:\\Windows\\system32\\x.mp4")]
    public async Task CreateMemeOrder_RejectsUnsafeFilePath(string filePath)
    {
        var memeService = new Mock<IRandomMemeService>();
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            Mock.Of<IMediaStorageService>(),
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );

        var result = await controller.CreateMemeOrder(
            new CreateMemeOrderDto { FilePath = filePath, MemeTypeId = 1 },
            TestContext.Current.CancellationToken
        );

        Assert.IsType<OkObjectResult>(result.Result);
        memeService.Verify(
            service =>
                service.CreateMemeOrderAsync(It.IsAny<MemeOrder>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData("Alerts/random_meme/videos/x.mp4")]
    [InlineData("/Alerts/random_meme/videos/x.mp4")]
    [InlineData("Alerts\\random_meme\\videos\\x.mp4")]
    [InlineData("videos/x.mp4")]
    public async Task CreateMemeOrder_AcceptsStoredPathForms(string filePath)
    {
        var memeService = new Mock<IRandomMemeService>();
        memeService
            .Setup(service =>
                service.CreateMemeOrderAsync(It.IsAny<MemeOrder>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new MemeOrder
                {
                    Id = Guid.NewGuid(),
                    FilePath = filePath,
                    MemeTypeId = 1,
                    Order = 1,
                }
            );
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            Mock.Of<IMediaStorageService>(),
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );

        var result = await controller.CreateMemeOrder(
            new CreateMemeOrderDto { FilePath = filePath, MemeTypeId = 1 },
            TestContext.Current.CancellationToken
        );

        Assert.IsType<OkObjectResult>(result.Result);
        memeService.Verify(
            service =>
                service.CreateMemeOrderAsync(It.IsAny<MemeOrder>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task GetMemeFile_RethrowsCancellationWithoutSwallowingIt()
    {
        var orderId = Guid.NewGuid();
        var memeService = new Mock<IRandomMemeService>();
        memeService
            .Setup(service => service.GetMemeOrderByIdAsync(orderId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            Mock.Of<IMediaStorageService>(),
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.GetMemeFile(orderId, cts.Token)
        );
    }

    [Fact]
    public async Task GetRandomMemeFile_RethrowsCancellationWithoutSwallowingIt()
    {
        var memeService = new Mock<IRandomMemeService>();
        memeService
            .Setup(service => service.GetRandomMemeAsync(null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            Mock.Of<IMediaStorageService>(),
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.GetRandomMemeFile(null, cts.Token)
        );
    }

    [Fact]
    public async Task UpdateMemeOrder_RejectsUnsafeFilePath()
    {
        var memeService = new Mock<IRandomMemeService>();
        var controller = new RandomMemeController(
            memeService.Object,
            Mock.Of<IRandomMemePlaybackService>(),
            Mock.Of<IMediaStorageService>(),
            new StubWebHostEnvironment(_webRoot),
            NullLogger<RandomMemeController>.Instance
        );

        var result = await controller.UpdateMemeOrder(
            Guid.NewGuid(),
            new UpdateMemeOrderDto
            {
                FilePath = "Alerts/../../x.mp4",
                MemeTypeId = 1,
                Order = 1,
            },
            TestContext.Current.CancellationToken
        );

        Assert.IsType<OkObjectResult>(result.Result);
        memeService.Verify(
            service =>
                service.UpdateMemeOrderAsync(It.IsAny<MemeOrder>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    private sealed class StubWebHostEnvironment(string webRoot) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = webRoot;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "MARS.MediaStorage.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string EnvironmentName { get; set; } = "Test";
    }
}
