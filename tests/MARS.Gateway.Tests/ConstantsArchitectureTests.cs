namespace MARS.Gateway.Tests;

using System.IO;
using System.Linq;

/// <summary>
/// Архитектурное правило: общие константы живут только в MARS.Shared.Constants.
/// </summary>
public class ConstantsArchitectureTests
{
    private static string RepoRoot()
    {
        // tests/MARS.Gateway.Tests -> корень репозитория
        return Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")
        );
    }

    [Fact]
    public void ВSrcНетПубличныхИлиInternalConstВнеСборкиКонстант()
    {
        var root = RepoRoot();
        var src = Path.Combine(root, "src");
        var constantsRoot = Path.Combine(src, "MARS.Shared", "MARS.Shared.Constants");
        var violations = new List<string>();

        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (
                file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)
            )
            {
                continue;
            }

            if (
                file.StartsWith(
                    constantsRoot + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal
                )
            )
            {
                continue;
            }

            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (
                    System.Text.RegularExpressions.Regex.IsMatch(
                        line,
                        @"^\s*(public|internal)\s+(static\s+)?const\s+"
                    )
                )
                {
                    violations.Add($"{Path.GetRelativePath(root, file)}:{i + 1}: {line.Trim()}");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "public/internal const вне MARS.Shared.Constants: " + string.Join("; ", violations)
        );
    }

    [Fact]
    public void DotNetDockerfileКопируютПроектКонстант()
    {
        var root = RepoRoot();
        var dockerfiles = Directory
            .EnumerateFiles(root, "Dockerfile", SearchOption.AllDirectories)
            .Where(path => !path.Contains("node_modules"))
            .ToList();

        var violations = new List<string>();

        foreach (var dockerfile in dockerfiles)
        {
            var content = File.ReadAllText(dockerfile);
            if (!content.Contains("dotnet restore") && !content.Contains("dotnet build"))
            {
                continue;
            }

            var hasConstantsProject = content.Contains(
                "MARS.Shared.Constants/MARS.Shared.Constants.csproj"
            );
            var copiesWholeShared = content.Contains("src/MARS.Shared/");

            if (!hasConstantsProject && !copiesWholeShared)
            {
                violations.Add(Path.GetRelativePath(root, dockerfile));
            }
        }

        Assert.True(
            violations.Count == 0,
            "Dockerfile не копирует MARS.Shared.Constants: " + string.Join(", ", violations)
        );
    }

    /// <summary>
    /// Валидатор <c>.constants</c> живёт в Directory.Build.targets и выполняется
    /// при сборке, поэтому образ без файла падал бы уже в Docker. Проверка
    /// заранее называет забытый Dockerfile.
    /// </summary>
    [Fact]
    public void DotNetDockerfileКопируютФайлКонстант()
    {
        var root = RepoRoot();
        var violations = Directory
            .EnumerateFiles(root, "Dockerfile", SearchOption.AllDirectories)
            .Where(path => !path.Contains("node_modules"))
            .Where(path =>
            {
                var content = File.ReadAllText(path);
                return (content.Contains("dotnet restore") || content.Contains("dotnet build"))
                    && !content.Contains(".constants");
            })
            .Select(path => Path.GetRelativePath(root, path))
            .ToList();

        Assert.True(
            violations.Count == 0,
            ".NET Dockerfile не копирует .constants: " + string.Join(", ", violations)
        );
    }
}
