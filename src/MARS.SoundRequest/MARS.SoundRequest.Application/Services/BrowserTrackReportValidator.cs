using MARS.Shared.Constants.SoundRequest;
using MARS.SoundRequest.Application.Models;

namespace MARS.SoundRequest.Application.Services;

/// <summary>
/// Проверка отчёта userscript'а до попадания в хранилище.
/// </summary>
public static class BrowserTrackReportValidator
{
    public static bool TryValidate(
        BrowserTrackReportRequest? request,
        out BrowserTrackReport? report,
        out string error
    )
    {
        report = null;

        if (request is null)
        {
            error = "Пустой запрос";
            return false;
        }

        if (!IsKnownSource(request.Source))
        {
            error = "Неизвестный источник трека";
            return false;
        }

        if (request.Playing is not { } playing)
        {
            error = "Не указано поле playing";
            return false;
        }

        if (
            string.IsNullOrWhiteSpace(request.TabId)
            || request.TabId.Length > BrowserTrackConstants.MaxTabIdLength
        )
        {
            error = "Некорректный или отсутствующий tabId";
            return false;
        }

        if (request.StartedAt is not { } startedAt || startedAt <= 0)
        {
            error = "Некорректное или отсутствующее поле startedAt";
            return false;
        }

        if (request.Title is { Length: > BrowserTrackConstants.MaxTextLength })
        {
            error = "Слишком длинное название трека";
            return false;
        }

        if (playing && string.IsNullOrWhiteSpace(request.Title))
        {
            error = "Не указано название трека";
            return false;
        }

        if (!TryValidateOptionalText(request.Artist, out var artist))
        {
            error = "Слишком длинное имя исполнителя";
            return false;
        }

        if (!TryValidateOptionalText(request.Album, out var album))
        {
            error = "Слишком длинный альбом";
            return false;
        }

        if (!TryValidateUrl(request.ArtworkUrl, out var artworkUrl))
        {
            error = "Некорректная ссылка на обложку";
            return false;
        }

        if (!TryValidateUrl(request.Url, out var url))
        {
            error = "Некорректная ссылка на трек";
            return false;
        }

        if (
            request.DurationSeconds is { } durationSeconds
            && (
                !double.IsFinite(durationSeconds)
                || durationSeconds <= 0
                || durationSeconds > BrowserTrackConstants.MaxDurationSeconds
            )
        )
        {
            error = "Некорректная длительность трека";
            return false;
        }

        var positionSeconds = request.PositionSeconds ?? 0;
        if (
            !double.IsFinite(positionSeconds)
            || positionSeconds < 0
            || positionSeconds > BrowserTrackConstants.MaxPositionSeconds
        )
        {
            error = "Некорректная позиция трека";
            return false;
        }

        report = new BrowserTrackReport
        {
            Source = request.Source!,
            Title = request.Title ?? string.Empty,
            Artist = artist,
            Album = album,
            ArtworkUrl = artworkUrl,
            Url = url,
            DurationSeconds = request.DurationSeconds,
            PositionSeconds = positionSeconds,
            Playing = playing,
            TabId = request.TabId,
            StartedAt = startedAt,
        };
        error = string.Empty;
        return true;
    }

    private static bool IsKnownSource(string? source) =>
        source
            is BrowserTrackConstants.SourceYouTube
                or BrowserTrackConstants.SourceYandexMusic
                or BrowserTrackConstants.SourceSoundCloud;

    private static bool TryValidateOptionalText(string? value, out string? normalized)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = null;
            return true;
        }

        if (value.Length > BrowserTrackConstants.MaxTextLength)
        {
            normalized = null;
            return false;
        }

        normalized = value;
        return true;
    }

    private static bool TryValidateUrl(string? value, out string? normalized)
    {
        if (value is null)
        {
            normalized = null;
            return true;
        }

        if (
            string.IsNullOrWhiteSpace(value)
            || value.Length > BrowserTrackConstants.MaxUrlLength
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        )
        {
            normalized = null;
            return false;
        }

        normalized = value;
        return true;
    }
}
