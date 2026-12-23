using System.Text.RegularExpressions;
using MARS.SoundRequest.Application.Models;

namespace MARS.SoundRequest.Infrastructure.Services.Spotify;

/// <summary>
/// Распознаёт ссылки Spotify и получает метаданные трека. Звук берётся с
/// YouTube (yt-dlp), поэтому поддерживаются только ссылки на отдельные треки.
/// </summary>
public sealed class SpotifyResolver(SpotifyApiClient apiClient)
{
    private const string SpotifyScheme = "spotify:";
    private const string TrackUriPrefix = "spotify:track:";
    private const string SpotifyHost = "open.spotify.com";

    private static readonly Regex TrackIdPattern = new(
        "^[0-9A-Za-z]{22}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    public bool IsConfigured => apiClient.IsConfigured;

    public Task<SpotifyTrackMetadata?> ResolveTrackAsync(
        string trackId,
        CancellationToken cancellationToken
    ) => apiClient.GetTrackAsync(trackId, cancellationToken);

    /// <summary>Любая ссылка или URI Spotify, включая альбомы и плейлисты.</summary>
    public static bool IsSpotifyUrl(string? value)
    {
        var result = false;

        if (!string.IsNullOrWhiteSpace(value))
        {
            var trimmed = value.Trim();

            if (trimmed.StartsWith(SpotifyScheme, StringComparison.OrdinalIgnoreCase))
            {
                result = true;
            }
            else if (
                Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                && (
                    string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        uri.Scheme,
                        Uri.UriSchemeHttps,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            )
            {
                result =
                    uri.Host.Equals(SpotifyHost, StringComparison.OrdinalIgnoreCase)
                    || uri.Host.EndsWith(".spotify.com", StringComparison.OrdinalIgnoreCase);
            }
        }

        return result;
    }

    /// <summary>Id трека из ссылки или URI Spotify; для альбомов и плейлистов — null.</summary>
    public static string? ExtractTrackId(string? value)
    {
        string? result = null;

        if (!string.IsNullOrWhiteSpace(value))
        {
            var trimmed = value.Trim();

            if (trimmed.StartsWith(TrackUriPrefix, StringComparison.OrdinalIgnoreCase))
            {
                result = ValidateTrackId(trimmed[TrackUriPrefix.Length..]);
            }
            else if (
                Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                && (
                    string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        uri.Scheme,
                        Uri.UriSchemeHttps,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                && (
                    uri.Host.Equals(SpotifyHost, StringComparison.OrdinalIgnoreCase)
                    || uri.Host.EndsWith(".spotify.com", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                var segments = uri.AbsolutePath.Split(
                    '/',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );

                // Путь может начинаться с локали: /intl-ru/track/{id}.
                for (var index = 0; index < segments.Length - 1; index++)
                {
                    if (string.Equals(segments[index], "track", StringComparison.OrdinalIgnoreCase))
                    {
                        result = ValidateTrackId(segments[index + 1]);
                        break;
                    }
                }
            }
        }

        return result;
    }

    private static string? ValidateTrackId(string candidate) =>
        TrackIdPattern.IsMatch(candidate) ? candidate : null;
}
