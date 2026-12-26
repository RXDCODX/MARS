using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.MediaStorage.Tests.Services;

/// <summary>
/// Привязка MediaStorage-алертов к наградам Twitch по стоимости на реальном
/// PostgreSQL: проверяется, что меняются только алерты с совпавшей стоимостью и
/// что повторный вызов ничего не перезаписывает.
/// </summary>
public sealed class AlertServiceTwitchBindingTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly AlertService _service;

    public AlertServiceTwitchBindingTests()
    {
        _service = new AlertService(
            _factory,
            NullLogger<AlertService>.Instance,
            Mock.Of<IMediaFileStorageService>(),
            Mock.Of<IMediaStorageService>(),
            Mock.Of<IMediaInspector>(),
            Mock.Of<IMediaTranscoder>(),
            Mock.Of<IWebHostEnvironment>()
        );
    }

    public void Dispose() => _factory.Dispose();

    private static MediaInfo CreateAlert(int cost, Guid? twitchGuid, string name) =>
        new()
        {
            TextInfo = new MediaTextInfo { Text = name, TriggerWord = string.Empty },
            FileInfo = new MediaFileInfo
            {
                Type = MediaType.Image,
                FilePath = $"/Alerts/uploaded_mems/{name}.png",
                FileName = $"{name}.png",
                Extension = ".png",
                IsLocalFile = true,
            },
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo
            {
                DisplayName = name,
                IsEnabled = true,
                TwitchPointsCost = cost,
                TwitchGuid = twitchGuid,
                Priority = MediaAlertPriority.Normal,
                Duration = 5,
                Volume = 100,
            },
            StylesInfo = new MediaStylesInfo(),
        };

    [Fact]
    public async Task BindTwitchGuidsByCostAsync_Обновляет_Совпавшие_Стоимости_И_Идемпотентен()
    {
        var ct = TestContext.Current.CancellationToken;
        var emptyGuidAlert = CreateAlert(7341, Guid.Empty, "empty-guid");
        var staleGuidAlert = CreateAlert(7342, Guid.NewGuid(), "stale-guid");
        var nullGuidAlert = CreateAlert(7344, null, "null-guid");
        var sameCostAlert = CreateAlert(7344, Guid.NewGuid(), "same-cost");
        var otherCostGuid = Guid.NewGuid();
        var otherCostAlert = CreateAlert(7343, otherCostGuid, "other-cost");
        var newFirstGuid = Guid.NewGuid();
        var newSecondGuid = Guid.NewGuid();
        var newThirdGuid = Guid.NewGuid();

        await using (var seed = await _factory.CreateDbContextAsync(ct))
        {
            seed.Alerts.AddRange(
                emptyGuidAlert,
                staleGuidAlert,
                nullGuidAlert,
                sameCostAlert,
                otherCostAlert
            );
            await seed.SaveChangesAsync(ct);
        }

        var bindings = new Dictionary<int, Guid>
        {
            [7341] = newFirstGuid,
            [7342] = newSecondGuid,
            [7344] = newThirdGuid,
        };

        var firstUpdated = await _service.BindTwitchGuidsByCostAsync(bindings, ct);

        Assert.Equal(4, firstUpdated);
        await using (var check = await _factory.CreateDbContextAsync(ct))
        {
            var stored = (await check.Alerts.ToListAsync(ct)).ToDictionary(alert => alert.Id);
            Assert.Equal(newFirstGuid, stored[emptyGuidAlert.Id].MetaInfo.TwitchGuid);
            Assert.Equal(newSecondGuid, stored[staleGuidAlert.Id].MetaInfo.TwitchGuid);
            Assert.Equal(newThirdGuid, stored[nullGuidAlert.Id].MetaInfo.TwitchGuid);
            Assert.Equal(newThirdGuid, stored[sameCostAlert.Id].MetaInfo.TwitchGuid);
            Assert.Equal(otherCostGuid, stored[otherCostAlert.Id].MetaInfo.TwitchGuid);
            Assert.Equal(7343, stored[otherCostAlert.Id].MetaInfo.TwitchPointsCost);
        }

        var secondUpdated = await _service.BindTwitchGuidsByCostAsync(bindings, ct);

        Assert.Equal(0, secondUpdated);
    }
}
