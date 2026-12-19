using System.Diagnostics.CodeAnalysis;

namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Скачанное аудио по URL: фактический контейнер и выбранный формат.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed record YouTubeDownloadedAudio(string? Container, string? FormatId);
