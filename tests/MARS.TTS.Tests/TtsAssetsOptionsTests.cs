using MARS.TTS.Application.Models;

namespace MARS.TTS.Tests;

public class TtsAssetsOptionsTests
{
    private static readonly string ContentRoot = Path.Combine(
        Path.GetPathRoot(Environment.CurrentDirectory)!,
        "app"
    );

    [Fact]
    public void ResolveRoot_UsesDefaultAssetsUnderContentRoot()
    {
        var resolved = TtsAssetsOptions.ResolveRoot(null, ContentRoot);

        Assert.Equal(Path.GetFullPath("assets", ContentRoot), resolved);
    }

    [Fact]
    public void ResolveRoot_PreservesAbsoluteOverride()
    {
        Assert.Equal("/custom/assets", TtsAssetsOptions.ResolveRoot("/custom/assets", ContentRoot));
    }

    [Fact]
    public void ResolveRoot_CombinesRelativeOverrideWithContentRoot()
    {
        Assert.Equal(
            Path.GetFullPath("src/MARS.TTS/assets", ContentRoot),
            TtsAssetsOptions.ResolveRoot("src/MARS.TTS/assets", ContentRoot)
        );
    }
}
