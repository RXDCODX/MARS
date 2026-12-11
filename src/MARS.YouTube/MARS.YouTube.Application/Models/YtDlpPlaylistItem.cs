namespace MARS.YouTube.Application.Models;

/// <summary>
/// Плейлист из плоского списка yt-dlp.
/// </summary>
public sealed record YtDlpPlaylistItem(string PlaylistId, string Title, string? Author);
