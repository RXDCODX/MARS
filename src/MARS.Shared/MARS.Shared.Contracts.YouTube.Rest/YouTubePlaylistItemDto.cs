namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Плейлист из поисковой выдачи YouTube.
/// </summary>
public sealed record YouTubePlaylistItemDto(
    string PlaylistId,
    string Title,
    string? Author,
    string Url
);
