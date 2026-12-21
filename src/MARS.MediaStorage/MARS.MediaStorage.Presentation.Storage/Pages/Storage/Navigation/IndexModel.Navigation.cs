using System.Text;
using MARS.MediaStorage.Application.Git;
using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Application.Storage;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace MARS.MediaStorage.Presentation.Storage.Pages.Storage;

public sealed partial class IndexModel
{
    /// <summary>
    /// Сколько файлов показывать в узле дерева. В каталогах вроде miku_monday
    /// лежат сотни файлов: полный список в дереве вытесняет сами каталоги.
    /// </summary>
    private const int TreeFileLimit = 40;

    public string DirectoryUrl(string? directory) =>
        BuildUrl(directory, null, 1, false, null, Expanded);

    public string PreviewPageUrl(string relativePath)
    {
        var normalized = MediaPath.Normalize(relativePath);
        return BuildUrl(GetParentDirectory(normalized), null, 1, false, normalized, Expanded);
    }

    public string FileDownloadUrl(string relativePath) =>
        $"/api/MediaStorage/file?path={Uri.EscapeDataString(MediaPath.Normalize(relativePath))}";

    public static string GetTreeFileDisplayName(string fileName) => GetFileDisplayName(fileName);

    /// <summary>
    /// Returns a file name without its extension for display in lists and the
    /// tree. Dotfiles such as <c>.gitignore</c> keep their full name.
    /// </summary>
    public static string GetFileDisplayName(string fileName)
    {
        var name = Path.GetFileName(fileName);
        var extension = Path.GetExtension(name);
        if (extension.Length == 0 || name.Length == extension.Length)
        {
            return name;
        }

        return name[..^extension.Length];
    }

    /// <summary>
    /// Семантическая группа файла: от неё зависят цвет иконки и подсветка, а не
    /// конкретное расширение. Неизвестные расширения получают нейтральный тон.
    /// </summary>
    public static string GetFileTone(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png"
            or ".jpg"
            or ".jpeg"
            or ".gif"
            or ".webp"
            or ".avif"
            or ".bmp"
            or ".svg"
            or ".tiff" => "image",
            ".mp4" or ".webm" or ".ogv" or ".mov" or ".avi" or ".wmv" or ".mkv" or ".m4v" =>
                "video",
            ".mp3" or ".wav" or ".ogg" or ".opus" or ".flac" or ".m4a" or ".aac" => "audio",
            ".pdf" => "pdf",
            ".txt" or ".log" or ".md" or ".markdown" => "text",
            ".json"
            or ".xml"
            or ".yaml"
            or ".yml"
            or ".csv"
            or ".cs"
            or ".js"
            or ".mjs"
            or ".ts"
            or ".tsx"
            or ".html"
            or ".css"
            or ".cshtml" => "code",
            _ => "file",
        };

    /// <summary>Идентификатор символа в SVG-спрайте для файла.</summary>
    public static string GetFileIcon(string fileName) =>
        GetFileTone(fileName) switch
        {
            "image" => "i-image",
            "video" => "i-video",
            "audio" => "i-audio",
            "pdf" => "i-pdf",
            "text" => "i-text",
            "code" => "i-code",
            _ => "i-file",
        };

    /// <summary>Расширение для бейджа рядом с именем файла.</summary>
    public static string GetFileExtensionLabel(string fileName)
    {
        var name = Path.GetFileName(fileName);
        var extension = Path.GetExtension(name);
        // У дотфайлов вроде .gitignore «расширением» оказывается всё имя целиком.
        if (extension.Length <= 1 || extension.Length == name.Length)
        {
            return string.Empty;
        }

        return extension[1..].ToUpperInvariant();
    }

    public string TrashUrl => BuildUrl(null, null, 1, true, null);

    public string BrowseUrl => BuildUrl(CurrentDirectory, null, 1, false, null, Expanded);

    /// <summary>Ссылка на раздел поиска (пустой запрос — приглашение ввести его).</summary>
    public string SearchUrl => BuildUrl(CurrentDirectory, string.Empty, 1, false, null, Expanded);

    public string SortUrl(string column)
    {
        var direction = SortColumn == column && SortDirection == "asc" ? "desc" : "asc";
        return BuildUrl(
            CurrentDirectory,
            SearchQuery,
            PageNumber,
            ShowTrash,
            PreviewPath,
            Expanded,
            column,
            direction
        );
    }

    /// <summary>Значение <c>aria-sort</c> для заголовка сортируемой колонки.</summary>
    public string AriaSort(string column) =>
        SortColumn != column ? "none"
        : SortDirection == "asc" ? "ascending"
        : "descending";

    public string SearchPageUrl(int page) =>
        BuildUrl(CurrentDirectory, SearchQuery, page, false, null, Expanded);

    public static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 Б";
        }

        string[] units = ["Б", "КБ", "МБ", "ГБ", "ТБ"];
        var value = (double)bytes;
        var unit = 0;

        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.##} {units[unit]}";
    }

    public static string FormatDate(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "—";

    /// <summary>
    /// Русская форма числительного: 1 папка, 2 папки, 11 папок.
    /// </summary>
    public static string Plural(int count, string one, string few, string many)
    {
        var absolute = Math.Abs(count);
        var lastTwo = absolute % 100;
        if (lastTwo is >= 11 and <= 14)
        {
            return many;
        }

        return (absolute % 10) switch
        {
            1 => one,
            2 or 3 or 4 => few,
            _ => many,
        };
    }
}
