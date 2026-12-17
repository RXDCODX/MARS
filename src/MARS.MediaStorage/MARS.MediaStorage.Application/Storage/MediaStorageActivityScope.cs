namespace MARS.MediaStorage.Application.Storage;

/// <summary>
/// Подавляет записи бизнес-активности хранилища на время составной операции,
/// чтобы контроллер записал один итог вместо записей каждого внутреннего шага.
/// </summary>
public static class MediaStorageActivityScope
{
    private static readonly AsyncLocal<int> Suppressed = new();

    public static bool IsSuppressed => Suppressed.Value > 0;

    public static IDisposable Suppress()
    {
        Suppressed.Value++;
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Suppressed.Value = Math.Max(0, Suppressed.Value - 1);
        }
    }
}
