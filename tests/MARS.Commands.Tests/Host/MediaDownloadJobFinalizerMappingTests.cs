using System.Reflection;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Host.Services;

namespace MARS.Commands.Tests.Host;

public sealed class MediaDownloadJobFinalizerMappingTests
{
    [Theory]
    [InlineData(1, CommandAttachmentKind.Video)]
    [InlineData(2, CommandAttachmentKind.Audio)]
    [InlineData(null, CommandAttachmentKind.File)]
    public void ArtifactKindMapsToMatchingDeliveryKind(
        int? artifactKind,
        CommandAttachmentKind expected
    )
    {
        var method = typeof(MediaDownloadJobFinalizer).GetMethod(
            "MapKind",
            BindingFlags.Static | BindingFlags.NonPublic
        );

        Assert.NotNull(method);
        Assert.Equal(expected, (CommandAttachmentKind)method.Invoke(null, [artifactKind])!);
    }
}
