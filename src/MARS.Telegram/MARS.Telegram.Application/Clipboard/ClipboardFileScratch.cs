using System.Collections.Concurrent;

namespace MARS.Telegram.Application.Clipboard;

/// <summary>
/// Provides in-memory storage functionality for the application.
/// </summary>
/// <summary>
/// Локальный секундный scratch-буфер файлов для clipboard-фичи.
/// Не для оверлея: постоянное хранилище файлов владеет MARS.MediaStorage.
/// </summary>
public static class ClipboardFileScratch
{
    private static readonly ConcurrentDictionary<string, MemoryFile> FileStorage;

    static ClipboardFileScratch()
    {
        FileStorage = [];
    }

    public static async Task<string> AddFileAsync(string fileName, byte[] fileContent)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentNullException(nameof(fileName), "Имя файла не может быть пустым");
        }

        if (FileExists(fileName))
        {
            await IncrementUseCounterAsync(fileName);
            return "/memory" + fileName;
        }

        var extension = Path.GetExtension(fileName);

        var content = new MemoryFile
        {
            Extension = extension,
            FileContent = fileContent,
            FileName = fileName,
            UseCount = 1,
        };

        FileStorage.AddOrUpdate(fileName, content, (_, _) => content);

        return "/memory" + fileName;
    }

    private static async Task IncrementUseCounterAsync(string fileName)
    {
        var isFound = FileStorage.TryGetValue(fileName, out var description);

        if (!isFound || description is null)
        {
            throw new NullReferenceException();
        }

        ++description.UseCount;
        while (!FileStorage.TryUpdate(fileName, description, description))
        {
            await Task.Delay(500);
        }
    }

    public static Task<(
        MemoryStream description,
        string contentType
    )> GetFileStreamWithContentTypeAsync(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentNullException(nameof(fileName), "Имя файла не может быть пустым");
        }

        if (!FileStorage.TryGetValue(fileName, out var description))
        {
            throw new FileNotFoundException($"Файл с именем '{fileName}' не найден в хранилище");
        }

        var stream = new MemoryStream(description.FileContent);

        return Task.FromResult((stream, description.GetContentType()));
    }

    public static bool FileExists(string fileName)
    {
        return !string.IsNullOrWhiteSpace(fileName) && FileStorage.ContainsKey(fileName);
    }

    public static async Task DeleteFileAsync(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentNullException(nameof(fileName), "Имя файла не может быть пустым");
        }

        var description = FileStorage[fileName];

        --description.UseCount;
        if (description.UseCount != 0)
        {
            return;
        }

        while (true)
        {
            var isRemoved = FileStorage.TryRemove(fileName, out var removedDescription);
            if (isRemoved)
            {
                if (removedDescription != null)
                {
                    Array.Clear(removedDescription.FileContent);
                }
                break;
            }
            else
            {
                if (description.UseCount != 0)
                {
                    break;
                }
                else
                {
                    await Task.Delay(500);
                }
            }
        }
    }

    public static Task<string[]> GetAllFileNamesAsync()
    {
        var fileNames = new string[FileStorage.Count];
        FileStorage.Keys.CopyTo(fileNames, 0);
        return Task.FromResult(fileNames);
    }

    public static Task ClearStorageAsync()
    {
        FileStorage.Clear();
        return Task.CompletedTask;
    }

    public static void ClearStorage()
    {
        FileStorage.Clear();
    }

    public static int FileCount => FileStorage.Count;

    public static ulong StorageSize =>
        Convert.ToUInt64(FileStorage.Values.Sum(e => e.FileContent.Length));

    private sealed class MemoryFile
    {
        public required string Extension { get; init; }
        public required byte[] FileContent { get; init; }
        public required string FileName { get; init; }
        public int UseCount { get; set; }

        public string GetContentType()
        {
            return Extension.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                ".bmp" => "image/bmp",
                ".tiff" or ".tif" => "image/tiff",
                ".svg" => "image/svg+xml",
                ".mp4" => "video/mp4",
                ".webm" => "video/webm",
                ".mov" => "video/quicktime",
                ".mkv" => "video/x-matroska",
                ".avi" => "video/x-msvideo",
                ".wmv" => "video/x-ms-wmv",
                ".mpeg" or ".mpg" => "video/mpeg",
                ".mp3" => "audio/mpeg",
                ".ogg" => "audio/ogg",
                ".aac" => "audio/aac",
                ".flac" => "audio/flac",
                ".wav" => "audio/wav",
                ".opus" => "audio/opus",
                ".weba" => "audio/webm",
                ".pdf" => "application/pdf",
                ".zip" => "application/zip",
                ".rar" => "application/vnd.rar",
                ".7z" => "application/x-7z-compressed",
                ".gz" => "application/gzip",
                ".tar" => "application/x-tar",
                ".bz2" => "application/x-bzip2",
                ".txt" => "text/plain",
                ".html" or ".htm" => "text/html",
                ".json" => "application/json",
                ".xml" => "application/xml",
                _ => "application/octet-stream",
            };
        }
    }
}
