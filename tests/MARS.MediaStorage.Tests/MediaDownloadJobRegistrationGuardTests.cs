using MARS.TestKit;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Защитный тест: MediaStorage использует IYouTubeApi и IYtDlpMediaApi в
/// IMediaDownloadJobProcessor. Их регистрация через AddYtDlpYouTube в
/// Program.cs не должна случайно исчезнуть при рефакторинге.
/// </summary>
public class MediaDownloadJobRegistrationGuardTests
{
    [Fact]
    public void ProgramCs_RegistersYouTubeApis()
    {
        var source = File.ReadAllText(
            RepositoryFile.Find("src/MARS.MediaStorage/MARS.MediaStorage.Host/Program.cs")
        );

        Assert.Contains("AddYtDlpYouTube()", source);
        Assert.DoesNotContain("ISoundCloudApi", source);
    }
}
