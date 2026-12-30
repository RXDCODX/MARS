using MARS.MediaStorage.Models;
using Microsoft.EntityFrameworkCore;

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
    public void MediaMetaInfoDefaultsVoiceActivationToTrue()
    {
        Assert.True(new MediaMetaInfo { DisplayName = "Аяка" }.IsVoiceActivationEnabled);
    }

    private static MediaInfo Alert(string name) =>
        new()
        {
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
