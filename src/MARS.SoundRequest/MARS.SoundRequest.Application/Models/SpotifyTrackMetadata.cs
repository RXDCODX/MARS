namespace MARS.SoundRequest.Application.Models;

/// <summary>
/// Метаданные трека Spotify. Звук берётся с YouTube, поэтому длительность
/// нужна только для подбора ближайшего видео.
/// </summary>
public sealed record SpotifyTrackMetadata(
    string TrackId,
    string TrackName,
    string[] Authors,
    TimeSpan Duration,
    Uri? ArtworkUrl
);
