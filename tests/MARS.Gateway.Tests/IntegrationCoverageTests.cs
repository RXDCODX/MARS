namespace MARS.Gateway.Tests;

/// <summary>
/// Каждый host-сервис обязан иметь интеграционный проект и запись в матрице
/// <c>docs/development/integration-tests.md</c>; новые проекты обязаны быть в решении и CI.
/// </summary>
public sealed class IntegrationCoverageTests
{
    [Fact]
    public void EveryHostHasIntegrationProjectMatrixEntryAndCiRegistration()
    {
        var root = RepositoryRoot();
        var hosts = HostServices(root);
        var matrix = File.ReadAllText(
            Path.Combine(root, "docs", "development", "integration-tests.md")
        );
        var solution = File.ReadAllText(Path.Combine(root, "MARS.slnx"));
        var ci = File.ReadAllText(Path.Combine(root, ".github", "workflows", "ci.yml"));

        Assert.NotEmpty(hosts);

        var missing = new List<string>();
        foreach (var service in hosts)
        {
            var project = $"{service}.Integration.Tests";
            var projectPath = Path.Combine(root, "tests", project, project + ".csproj");
            if (!File.Exists(projectPath))
            {
                missing.Add($"{service}: нет tests/{project}/{project}.csproj");
                continue;
            }

            if (!matrix.Contains($"tests/{project}", StringComparison.Ordinal))
            {
                missing.Add(
                    $"{service}: нет записи tests/{project} в docs/development/integration-tests.md"
                );
            }

            if (!solution.Contains($"tests/{project}/{project}.csproj", StringComparison.Ordinal))
            {
                missing.Add($"{service}: нет в MARS.slnx");
            }

            if (!ci.Contains($"- {project}", StringComparison.Ordinal))
            {
                missing.Add($"{service}: нет в матрице ci.yml");
            }
        }

        Assert.True(
            missing.Count == 0,
            "Неполное интеграционное покрытие: " + string.Join("; ", missing)
        );
    }

    private static List<string> HostServices(string root)
    {
        var sources = Path.Combine(root, "src");
        var result = new List<string>();

        foreach (
            var program in Directory.EnumerateFiles(
                sources,
                "Program.cs",
                SearchOption.AllDirectories
            )
        )
        {
            if (
                program.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                || program.Contains(
                    $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"
                )
                || program.Contains(
                    $"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}"
                )
                || program.Contains(".Api.Specs", StringComparison.Ordinal)
                || program.Contains(
                    $"{Path.DirectorySeparatorChar}ClientUi{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal
                )
            )
            {
                continue;
            }

            var text = File.ReadAllText(program);
            if (!text.Contains("WebApplication.CreateBuilder", StringComparison.Ordinal))
            {
                continue;
            }

            var project = Directory
                .EnumerateFiles(Path.GetDirectoryName(program)!, "*.csproj")
                .FirstOrDefault();
            if (project is null)
            {
                continue;
            }

            var projectName = Path.GetFileNameWithoutExtension(project);
            var service =
                projectName.EndsWith(".Host", StringComparison.Ordinal)
                    ? projectName[..^".Host".Length]
                : projectName.EndsWith(".Api", StringComparison.Ordinal)
                    ? projectName[..^".Api".Length]
                : projectName;

            // Alerts' host project is MARS.Alerts.Api; strip .Api only when it is a host.
            if (service == "MARS.Gateway" || !result.Contains(service, StringComparer.Ordinal))
            {
                result.Add(service);
            }
        }

        return result.Order(StringComparer.Ordinal).ToList();
    }

    private static string RepositoryRoot()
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

        throw new InvalidOperationException("Repository root (MARS.slnx) not found.");
    }
}
