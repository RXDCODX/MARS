using MARS.Shared.Kernel.Observability;
using MARS.TestKit.Postgres;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Тестовое окружение для сервиса хранилища: реальная файловая система во
/// временном каталоге, PostgreSQL из Testcontainers и заглушка git, которая
/// лишь считает вызовы — сеть в тестах не нужна.
/// </summary>
/// <remarks>
/// Раньше база была SQLite in-memory с удерживаемым соединением. Хранилище
/// пользуется частичными индексами, уникальными ограничениями на путь и
/// <c>ExecuteUpdateAsync</c>, а это всё ведёт себя в SQLite иначе, чем в
/// PostgreSQL, на котором сервис работает.
/// </remarks>
public sealed class StorageTestContext : IDisposable
{
    public StorageTestContext()
    {
        Root = Path.Combine(Path.GetTempPath(), "mars-storage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);

        Factory = new TestDbContextFactory();
        Git = new RecordingGitService();
        Now = new DateTimeOffset(2026, 3, 15, 10, 30, 0, TimeSpan.Zero);
        Time = new FakeTimeProvider(Now);
    }

    public string Root { get; }

    public DateTimeOffset Now { get; }

    public FakeTimeProvider Time { get; }

    public TestDbContextFactory Factory { get; }

    public RecordingGitService Git { get; }

    public Mock<IBusinessActivityLogger> Activity { get; } = new();

    public MediaStorageService CreateService() =>
        new(
            Factory,
            Root,
            Git,
            Time,
            TimeSpan.FromDays(30),
            MaxUploadBytes,
            Activity.Object,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<MediaStorageService>.Instance
        );

    /// <summary>
    /// Лимит загрузки для тестов. По умолчанию большой, чтобы обычные файлы
    /// проходили; для проверки отказа по размеру создаётся сервис с меньшим.
    /// </summary>
    public long MaxUploadBytes { get; set; } = 95L * 1024 * 1024;

    public string WriteFile(string relativePath, string content = "x")
    {
        var full = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    public bool Exists(string relativePath) =>
        File.Exists(Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    public void Dispose()
    {
        Factory.Dispose();

        try
        {
            if (Directory.Exists(Root))
            {
                foreach (
                    var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
                )
                {
                    try
                    {
                        var a = File.GetAttributes(file);
                        if (a.HasFlag(FileAttributes.ReadOnly))
                        {
                            File.SetAttributes(file, a & ~FileAttributes.ReadOnly);
                        }
                    }
                    catch (IOException) { }
                }

                Directory.Delete(Root, true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
