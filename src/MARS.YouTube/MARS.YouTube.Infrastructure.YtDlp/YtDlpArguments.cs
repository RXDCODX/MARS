using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;

namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Единственное место, где формируются аргументы yt-dlp.
/// </summary>
public static class YtDlpArguments
{
    public const string AudioSelector = "bestaudio[ext=m4a]/bestaudio";
    public const int YandexMusicPlaylistMaxLimit = 25;

    public static IReadOnlyList<string> BuildMetadata(string videoUrl, YouTubeOptions options) =>
        WithCommon(options, "--dump-single-json", "--no-playlist", videoUrl);

    public static IReadOnlyList<string> BuildSearch(
        string query,
        int limit,
        YouTubeOptions options
    ) =>
        WithCommon(
            options,
            "--dump-single-json",
            "--no-playlist",
            "--flat-playlist",
            $"ytsearch{Math.Max(1, limit)}:{query}"
        );

    public static IReadOnlyList<string> BuildPlaylistSearch(
        string searchUrl,
        int limit,
        YouTubeOptions options
    ) =>
        WithCommon(
            options,
            "--dump-single-json",
            "--flat-playlist",
            "--playlist-end",
            Math.Max(1, limit).ToString(System.Globalization.CultureInfo.InvariantCulture),
            searchUrl
        );

    public static IReadOnlyList<string> BuildPlaylistVideos(
        string playlistUrl,
        YouTubeOptions options
    ) => WithCommon(options, "--dump-single-json", "--flat-playlist", playlistUrl);

    public static IReadOnlyList<string> BuildMediaPlaylistVideos(
        string playlistUrl,
        int limit,
        YouTubeOptions options
    )
    {
        if (!YouTubeUrls.IsYandexMusicUrl(playlistUrl))
        {
            return BuildPlaylistVideos(playlistUrl, options);
        }

        return WithCommon(
            options,
            "--dump-single-json",
            "--playlist-end",
            Math.Clamp(limit, 1, YandexMusicPlaylistMaxLimit)
                .ToString(System.Globalization.CultureInfo.InvariantCulture),
            playlistUrl
        );
    }

    public static IReadOnlyList<string> BuildDownload(
        YtDlpDownloadRequest request,
        YouTubeOptions options,
        string outputTemplate,
        string titleFilePath,
        string formatIdFilePath
    )
    {
        var sourceUrl = request.SourceUrl ?? YouTubeUrls.Watch(request.VideoId);
        var arguments = new List<string> { "--ignore-config" };

        // smart_preview приходит предупреждением в stderr; --no-warnings его подавит.
        if (!YouTubeUrls.IsYandexMusicUrl(sourceUrl))
        {
            arguments.Add("--no-warnings");
        }

        arguments.Add("--no-progress");
        arguments.Add("--newline");

        AddConnectionArguments(arguments, options);

        arguments.Add("--no-playlist");
        arguments.Add("--merge-output-format");
        arguments.Add("mp4");
        arguments.Add("-f");
        arguments.Add(BuildSelector(request));
        arguments.Add("-o");
        arguments.Add(outputTemplate);
        arguments.Add("--print-to-file");
        arguments.Add("after_move:%(title)s");
        arguments.Add(titleFilePath);
        arguments.Add("--print-to-file");
        arguments.Add("after_move:%(format_id)s");
        arguments.Add(formatIdFilePath);

        if (request.Kind == YouTubeDownloadKind.Video)
        {
            // Селектор предпочитает avc1, но допускает fallback на AV1/VP9.
            // yt-dlp сам решает, нужен ли remux/перекод: для готового h264 mp4
            // шаг ничего не делает.
            arguments.Add("--recode-video");
            arguments.Add("mp4");
        }

        arguments.Add(sourceUrl);

        return arguments;
    }

    public static string BuildSelector(YtDlpDownloadRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.FormatId))
        {
            var formatId = request.FormatId.Trim();

            // Явно выбранный video-only формат не содержит звука: yt-dlp должен
            // докачать лучшую аудио-дорожку и слить её с видео.
            return request.WithAudio ? $"{formatId}+bestaudio/best" : formatId;
        }

        if (request.Kind == YouTubeDownloadKind.Audio)
        {
            return AudioSelector;
        }

        var maxHeight = Math.Max(144, request.MaxHeight);

        return $"bestvideo[height<={maxHeight}][vcodec^=avc1]+bestaudio[acodec^=mp4a]/"
            + $"bestvideo[height<={maxHeight}]+bestaudio/"
            + $"best[height<={maxHeight}]";
    }

    private static IReadOnlyList<string> WithCommon(YouTubeOptions options, params string[] tail)
    {
        var arguments = new List<string>
        {
            "--ignore-config",
            "--no-warnings",
            "--no-progress",
            "--newline",
        };

        AddConnectionArguments(arguments, options);
        arguments.AddRange(tail);

        return arguments;
    }

    private static void AddConnectionArguments(List<string> arguments, YouTubeOptions options)
    {
        if (options.HasProxy)
        {
            arguments.Add("--proxy");
            arguments.Add(options.ProxyUrl.Trim());
        }

        if (options.HasCookies)
        {
            arguments.Add("--cookies");
            arguments.Add(options.CookiesFile.Trim());
        }

        if (options.HasPoTokenProvider)
        {
            arguments.Add("--extractor-args");
            arguments.Add("youtubepot-bgutilhttp:base_url=" + options.PoTokenProviderUrl.Trim());
        }

        arguments.Add("--plugin-dirs");
        arguments.Add(options.PluginsDirectory);
    }
}
