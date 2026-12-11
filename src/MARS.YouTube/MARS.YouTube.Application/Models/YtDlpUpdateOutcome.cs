namespace MARS.YouTube.Application.Models;

/// <summary>
/// Итог проверки обновлений.
/// </summary>
public sealed record YtDlpUpdateOutcome(bool Updated, string? Version);
