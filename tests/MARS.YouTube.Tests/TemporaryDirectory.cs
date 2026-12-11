namespace MARS.YouTube.Tests;

/// <summary>
/// Временный каталог на тест: удаляется даже при падении.
/// </summary>
internal sealed class TemporaryDirectory : IDisposable
{
    public TemporaryDirectory()
    {
        Root = Path.Combine(Path.GetTempPath(), "mars-youtube-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
        catch (IOException)
        {
            // Временный каталог ОС уберёт сама.
        }
        catch (UnauthorizedAccessException)
        {
            // См. выше.
        }
    }
}
