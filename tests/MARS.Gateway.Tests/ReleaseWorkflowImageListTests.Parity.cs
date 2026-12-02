using System.Text.RegularExpressions;

namespace MARS.Gateway.Tests;

/// <summary>
/// Паритет матрицы публикации с docker-compose.yml и файловой системой.
/// </summary>
public partial class ReleaseWorkflowImageListTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MARS.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.True(dir is not null, "Не найден корень репозитория (MARS.slnx).");
        return dir!.FullName;
    }

    [Fact]
    public void Matrix_dockerfiles_exist_on_disk()
    {
        var text = WorkflowText();
        var entries = Regex.Matches(
            text,
            @"- service:\s*(?<service>\S+)\r?\n\s+project:\s*(?<project>\S+)(?:\r?\n\s+dockerfile:\s*(?<dockerfile>\S+))?",
            RegexOptions.None
        );

        Assert.NotEmpty(entries);

        var root = RepoRoot();
        foreach (Match entry in entries)
        {
            var project = entry.Groups["project"].Value;
            var dockerfile = entry.Groups["dockerfile"].Success
                ? entry.Groups["dockerfile"].Value
                : "Dockerfile";
            var path = Path.Combine(
                root,
                "src",
                project.Replace('/', Path.DirectorySeparatorChar),
                dockerfile
            );

            Assert.True(
                File.Exists(path),
                $"Dockerfile не найден на диске: {path} (service={entry.Groups["service"].Value})"
            );
        }
    }

    [Fact]
    public void Matrix_matches_compose_services_with_build()
    {
        var workflow = WorkflowText();
        var matrix = MatrixServiceRegex()
            .Matches(workflow)
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        var composePath = Path.Combine(AppContext.BaseDirectory, "docker-compose.yml");
        Assert.True(File.Exists(composePath), $"Не найден docker-compose.yml: {composePath}");

        var composeServices = new HashSet<string>(StringComparer.Ordinal);
        var lines = File.ReadAllLines(composePath);
        var inServices = false;
        string? current = null;
        var hasBuild = false;

        foreach (var raw in lines)
        {
            if (raw.Length == 0 || raw.TrimStart().StartsWith('#'))
            {
                continue;
            }

            if (!char.IsWhiteSpace(raw[0]))
            {
                if (inServices && current is not null)
                {
                    if (hasBuild)
                        composeServices.Add(current);
                }

                inServices = raw.Trim() == "services:";
                current = null;
                hasBuild = false;
                continue;
            }

            if (!inServices)
            {
                continue;
            }

            if (raw.StartsWith("  ") && !raw.StartsWith("    ") && raw.TrimEnd().EndsWith(':'))
            {
                if (current is not null && hasBuild)
                {
                    composeServices.Add(current);
                }

                current = raw.Trim().TrimEnd(':');
                hasBuild = false;
                continue;
            }

            if (current is not null && Regex.IsMatch(raw, @"^\s+build:\s*$"))
            {
                hasBuild = true;
            }
        }

        if (inServices && current is not null && hasBuild)
        {
            composeServices.Add(current);
        }

        Assert.Equal(matrix.OrderBy(x => x), composeServices.OrderBy(x => x));
    }

    [Fact]
    public void Every_release_dockerfile_declares_version_arg()
    {
        var text = WorkflowText();
        var entries = Regex.Matches(
            text,
            @"- service:\s*(?<service>\S+)\r?\n\s+project:\s*(?<project>\S+)(?:\r?\n\s+dockerfile:\s*(?<dockerfile>\S+))?",
            RegexOptions.None
        );

        var root = RepoRoot();
        foreach (Match entry in entries)
        {
            var service = entry.Groups["service"].Value;
            if (service == "client-ui")
            {
                continue;
            }

            var project = entry.Groups["project"].Value;
            var dockerfile = entry.Groups["dockerfile"].Success
                ? entry.Groups["dockerfile"].Value
                : "Dockerfile";
            var path = Path.Combine(
                root,
                "src",
                project.Replace('/', Path.DirectorySeparatorChar),
                dockerfile
            );
            var content = File.ReadAllText(path);

            Assert.True(
                content.Contains("ARG VERSION=", StringComparison.Ordinal),
                $"В {path} нет `ARG VERSION=` — версия не будет проставлена."
            );
        }
    }
}
