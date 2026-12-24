namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Ответ на heartbeat userscript: нужно ли принудительно запустить синхронизацию.
/// </summary>
public sealed record CookieUserscriptHeartbeatResultDto(bool SyncRequested);
