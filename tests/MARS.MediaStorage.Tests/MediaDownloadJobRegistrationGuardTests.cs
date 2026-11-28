using MARS.TestKit;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Защитный тест: MediaStorage использует IYouTubeApi и ISoundCloudApi в
/// IMediaDownloadJobProcessor. Их регистрация в Program.cs не должна
/// случайно исчезнуть при рефакторинге: иначе контейнер остаётся healthy,
/// а все попытки скачать медиа падают при разрешении зависимости.
/// </summary>
public class MediaDownloadJobRegistrationGuardTests
{
    [Fact]
    public void ProgramCs_RegistersYouTubeAndSoundCloudApis()
    {
        var source = File.ReadAllText(
            RepositoryFile.Find("src/MARS.MediaStorage/MARS.MediaStorage.Host/Program.cs")
        );

        Assert.Contains("AddSingleton<IYouTubeApi, YoutubeExplodeApi>()", source);
        Assert.Contains("AddSingleton<ISoundCloudApi, SoundCloudApi>()", source);
    }
}
