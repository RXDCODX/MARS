using System.Diagnostics.CodeAnalysis;

namespace MARS.Platform.Infrastructure.YouTube;

[ExcludeFromCodeCoverage]
public sealed record YouTubeVideoStream(
    string FormatId,
    string Container,
    int Width,
    int Height,
    long BitsPerSecond
);
