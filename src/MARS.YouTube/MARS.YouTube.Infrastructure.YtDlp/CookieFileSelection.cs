namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Явный выбор файла cookies для одного запуска yt-dlp.
/// <c>FilePath = null</c> означает запуск без cookies и подавляет env-fallback.
/// </summary>
public sealed record CookieFileSelection(string? FilePath);
