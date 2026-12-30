using MARS.MediaStorage.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.MediaStorage.Tests.Services;

/// <summary>
/// Поле голосовой активации хранится в Alerts и по умолчанию включено.
/// </summary>
public sealed class VoiceActivationPersistenceTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task VoiceActivationFlagDefaultsTrueAndRoundTrips()
    {
        var ct = TestContext.Current.CancellationToken;
        var defaultAlert = Alert("default");
        var disabledAlert = Alert("disabled");
        disabledAlert.MetaInfo.IsVoiceActivationEnabled = false;

        await using (var seed = await _factory.CreateDbContextAsync(ct))
        {
            seed.Alerts.AddRange(defaultAlert, disabledAlert);
            await seed.SaveChangesAsync(ct);
        }

        await using var check = await _factory.CreateDbContextAsync(ct);
        var stored = await check
            .Alerts.AsNoTracking()
            .Where(alert => alert.Id == defaultAlert.Id || alert.Id == disabledAlert.Id)
            .ToDictionaryAsync(alert => alert.Id, ct);

        Assert.True(stored[defaultAlert.Id].MetaInfo.IsVoiceActivationEnabled);
        Assert.False(stored[disabledAlert.Id].MetaInfo.IsVoiceActivationEnabled);
    }

    [Fact]
    public async Task UpdateWithoutFilePersistsVoiceActivationFlag()
    {
        var ct = TestContext.Current.CancellationToken;
        var alert = Alert("update-flag");
        await using (var seed = await _factory.CreateDbContextAsync(ct))
        {
            seed.Alerts.Add(alert);
            await seed.SaveChangesAsync(ct);
        }

        var updated = Alert("update-flag", alert.Id);
        updated.MetaInfo.DisplayName = "Обновлённый алерт";
        updated.MetaInfo.IsVoiceActivationEnabled = false;
        var service = new AlertService(
            _factory,
            NullLogger<AlertService>.Instance,
            Mock.Of<IMediaFileStorageService>(),
            Mock.Of<IMediaStorageService>(),
            Mock.Of<IMediaInspector>(),
            Mock.Of<IMediaTranscoder>(),
            Mock.Of<IWebHostEnvironment>()
        );

        var result = await service.UpdateAsync(alert.Id, updated, file: null, ct);

        Assert.True(result.Succeeded, result.Error);
        await using var check = await _factory.CreateDbContextAsync(ct);
        var stored = await check.Alerts.SingleAsync(item => item.Id == alert.Id, ct);
        Assert.False(stored.MetaInfo.IsVoiceActivationEnabled);
        Assert.Equal("Обновлённый алерт", stored.MetaInfo.DisplayName);
    }

    [Fact]
    public void MediaMetaInfoDefaultsVoiceActivationToTrue()
    {
        Assert.True(new MediaMetaInfo { DisplayName = "Аяка" }.IsVoiceActivationEnabled);
    }

    private static MediaInfo Alert(string name, Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            TextInfo = new MediaTextInfo { Text = name, TriggerWord = name },
            FileInfo = new MediaFileInfo
            {
                Type = MediaType.Image,
                FilePath = $"/Alerts/uploaded_mems/{name}.png",
                FileName = $"{name}.png",
                Extension = ".png",
                IsLocalFile = true,
            },
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo { DisplayName = name, IsEnabled = true },
            StylesInfo = new MediaStylesInfo(),
        };
}
