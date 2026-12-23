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
    private const string TrackSegment = "track";
    private const string LocalePrefix = "intl-";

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
            result =
                trimmed.StartsWith(SpotifyScheme, StringComparison.OrdinalIgnoreCase)
                || TryGetWebUri(trimmed, out _);
        }

        return result;
    }

    /// <summary>
    /// Ссылка или URI, адресующий трек, даже если id в нём некорректен: по
    /// такой ссылке ответ отличается от альбома или плейлиста.
    /// </summary>
    public static bool IsTrackLink(string? value)
    {
        var result = false;

        if (!string.IsNullOrWhiteSpace(value))
        {
            var trimmed = value.Trim();
            result =
                trimmed.StartsWith(TrackUriPrefix, StringComparison.OrdinalIgnoreCase)
                || (TryGetWebUri(trimmed, out var uri) && TryGetTrackIdSegment(uri, out _));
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
                TryGetWebUri(trimmed, out var uri) && TryGetTrackIdSegment(uri, out var candidate)
            )
            {
                result = ValidateTrackId(candidate);
            }
        }

        return result;
    }

    private static bool TryGetWebUri(string value, out Uri uri)
    {
        var result = false;
        uri = null!;

        if (
            Uri.TryCreate(value, UriKind.Absolute, out var parsed)
            && parsed.Host.Equals(SpotifyHost, StringComparison.OrdinalIgnoreCase)
            && (
                string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    parsed.Scheme,
                    Uri.UriSchemeHttps,
                    StringComparison.OrdinalIgnoreCase
                )
            )
        )
        {
            result = true;
            uri = parsed;
        }

        return result;
    }

    /// <summary>Путь веб-ссылки: только /track/{id} или /intl-xx/track/{id}.</summary>
    private static bool TryGetTrackIdSegment(Uri uri, out string candidate)
    {
        candidate = string.Empty;
        var segments = uri.AbsolutePath.Split(
            '/',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        var trackIndex =
            segments.Length > 0
            && segments[0].StartsWith(LocalePrefix, StringComparison.OrdinalIgnoreCase)
                ? 1
                : 0;
        var result =
            segments.Length == trackIndex + 2
            && string.Equals(segments[trackIndex], TrackSegment, StringComparison.OrdinalIgnoreCase)
            && segments[trackIndex + 1].Length > 0;

        if (result)
        {
            candidate = segments[trackIndex + 1];
        }

        return result;
    }

    private static string? ValidateTrackId(string candidate) =>
        TrackIdPattern.IsMatch(candidate) ? candidate : null;
}
