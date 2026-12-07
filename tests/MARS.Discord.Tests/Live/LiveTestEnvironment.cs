using System.IO;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;

namespace MARS.Discord.Tests.Live;

/// <summary>
/// Значения из корневого <c>.env.development</c> для живых тестов.
/// </summary>
internal static class LiveTestEnvironment
{
    /// <summary>
    /// Читает файл окружения от каталога сборки вверх до корня репозитория.
    /// </summary>
    public static Dictionary<string, string?> Load()
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var root = FindRepositoryRoot();

        if (root is not null)
        {
            var path = Path.Combine(root, ".env.development");
            if (File.Exists(path))
            {
                foreach (var pair in MarsEnvironmentFile.Read(path))
                {
                    values[pair.Key] = pair.Value;
                }
            }
        }

        return values;
    }

    public static bool TryGet(Dictionary<string, string?> values, string key, out string value)
    {
        value = string.Empty;

        if (values.TryGetValue(key, out var raw) && !string.IsNullOrWhiteSpace(raw))
        {
            value = raw.Trim();
        }

        return value.Length > 0;
    }

    private static string? FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MARS.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
