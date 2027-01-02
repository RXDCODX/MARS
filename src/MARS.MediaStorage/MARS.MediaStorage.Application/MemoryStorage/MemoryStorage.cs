using System.Collections.Concurrent;
using MARS.MediaStorage.Application.Extensions;
using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Application.MemoryStorage;

/// <summary>
/// Внутрипроцессное хранилище медиа для оверлея.
/// </summary>
/// <remarks>
/// <para>
/// У файла есть счётчик ожидаемых потребителей (<c>UseCount</c>). Загрузка
/// объявляет одного потребителя, каждый GET уменьшает счётчик. Когда он дошёл до
/// нуля, файл ещё живёт <c>ttl</c> — за это время повторный запрос (второй
/// оверлей, перезагрузка страницы) успевает его забрать. Файл, который вообще
/// никто не запросил, удаляется по жёсткому пределу <c>maxAge</c>.
/// </para>
/// <para>
/// Мутации идут под одним замком: раньше объект мутировали и клали обратно в
/// словарь по той же ссылке, поэтому декремент и очистка контента могли
/// потеряться между потоками.
/// </para>
/// </remarks>
public static class MemoryStorage
{
    private static readonly ConcurrentDictionary<string, MemoryFile> FileStorage = [];
    private static readonly Lock SyncRoot = new();

    /// <summary>Часы хранилища. В тестах подменяются, чтобы проверить TTL.</summary>
    public static TimeProvider Clock { get; set; } = TimeProvider.System;

    public static async Task<string> AddFileAsync(string fileName, byte[] fileContent)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentNullException(nameof(fileName), "Имя файла не может быть пустым");
        }

        var key = NormalizeFileName(fileName);
        var extension = Path.GetExtension(key);
        var mediaType = await extension.GetFileMediaTypeAsync();
        var now = Clock.GetUtcNow();

        lock (SyncRoot)
        {
            if (FileStorage.TryGetValue(key, out var existing))
            {
                existing.UseCount =
                    existing.UseCount == ushort.MaxValue
                        ? ushort.MaxValue
                        : (ushort)(existing.UseCount + 1);
                existing.LastAccessUtc = now;
                return "/memory" + key;
            }

            var content = new MemoryFile
            {
                Exstension = extension,
                MediaType = mediaType,
                FileContent = fileContent,
                FileName = key,
                UseCount = 1,
                CreatedUtc = now,
            };

            FileStorage[key] = content;
        }

        return "/memory" + key;
    }

    /// <summary>
    /// Отмечает, что файл отдан потребителю: счётчик уменьшается, время доступа
    /// обновляется. Само удаление откладывается до истечения TTL.
    /// </summary>
    public static Task MarkServedAsync(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentNullException(nameof(fileName), "Имя файла не может быть пустым");
        }

        var key = NormalizeFileName(fileName);

        lock (SyncRoot)
        {
            if (FileStorage.TryGetValue(key, out var description))
            {
                description.UseCount =
                    description.UseCount > 0 ? (ushort)(description.UseCount - 1) : (ushort)0;
                description.LastAccessUtc = Clock.GetUtcNow();
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Удаляет файлы с истёкшим TTL и файлы старше жёсткого предела.
    /// Возвращает количество удалённых.
    /// </summary>
    public static Task<int> SweepExpiredAsync(DateTimeOffset now, TimeSpan ttl, TimeSpan maxAge)
    {
        var removed = 0;

        lock (SyncRoot)
        {
            foreach (var (key, file) in FileStorage)
            {
                if (!ShouldExpire(file, now, ttl, maxAge))
                {
                    continue;
                }

                if (FileStorage.TryRemove(key, out var description))
                {
                    Array.Clear(description.FileContent);
                    removed++;
                }
            }
        }

        return Task.FromResult(removed);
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

        var key = NormalizeFileName(fileName);

        lock (SyncRoot)
        {
            if (!FileStorage.TryGetValue(key, out var description))
            {
                throw new FileNotFoundException(
                    $"Файл с именем '{fileName}' не найден в хранилище"
                );
            }

            var stream = new MemoryStream(description.FileContent);
            return Task.FromResult((stream, description.GetContentType()));
        }
    }

    public static bool FileExists(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        var key = NormalizeFileName(fileName);

        lock (SyncRoot)
        {
            return FileStorage.ContainsKey(key);
        }
    }

    /// <summary>Немедленное удаление. Для плановой очистки используйте TTL.</summary>
    public static Task DeleteFileAsync(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentNullException(nameof(fileName), "Имя файла не может быть пустым");
        }

        var key = NormalizeFileName(fileName);

        lock (SyncRoot)
        {
            if (FileStorage.TryRemove(key, out var description))
            {
                Array.Clear(description.FileContent);
            }
        }

        return Task.CompletedTask;
    }

    public static Task<string[]> GetAllFileNamesAsync()
    {
        lock (SyncRoot)
        {
            return Task.FromResult(FileStorage.Keys.ToArray());
        }
    }

    public static Task ClearStorageAsync()
    {
        ClearStorage();
        return Task.CompletedTask;
    }

    public static void ClearStorage()
    {
        lock (SyncRoot)
        {
            FileStorage.Clear();
        }
    }

    public static int FileCount
    {
        get
        {
            lock (SyncRoot)
            {
                return FileStorage.Count;
            }
        }
    }

    public static ulong StorageSize
    {
        get
        {
            lock (SyncRoot)
            {
                return Convert.ToUInt64(FileStorage.Values.Sum(file => file.FileContent.Length));
            }
        }
    }

    private static string NormalizeFileName(string fileName) => "/" + fileName.TrimStart('/');

    private static bool ShouldExpire(
        MemoryFile file,
        DateTimeOffset now,
        TimeSpan ttl,
        TimeSpan maxAge
    )
    {
        if (maxAge > TimeSpan.Zero && now - file.CreatedUtc >= maxAge)
        {
            return true;
        }

        if (file.UseCount > 0)
        {
            return false;
        }

        var sinceLastUse = file.LastAccessUtc ?? file.CreatedUtc;
        return now - sinceLastUse >= ttl;
    }
}
