using System.Text.RegularExpressions;

namespace MARS.Gateway.Tests;

/// <summary>
/// Инварианты Docker-сборки .NET-сервисов: общий restore/shared-слой,
/// кэш-маунты NuGet, отсутствие двойной компиляции и non-root финальный образ.
/// </summary>
public partial class DockerBuildCacheTests
{
    private const string SharedStageStart = "FROM mcr.microsoft.com/dotnet/sdk:11.0 AS sdk";
    private const string ServiceStageStart = "FROM shared AS publish";

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MARS.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.True(directory is not null, "Не найден корень репозитория (MARS.slnx).");
        return directory!.FullName;
    }

    private static List<string> DotNetDockerfiles()
    {
        var root = RepoRoot();
        var result = Directory
            .EnumerateFiles(Path.Combine(root, "src"), "Dockerfile", SearchOption.AllDirectories)
            .Where(path => !path.Contains("node_modules", StringComparison.Ordinal))
            .Where(path =>
                File.ReadAllText(path).Contains("dotnet publish", StringComparison.Ordinal)
            )
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(result);
        return result;
    }

    [Fact]
    public void RestoreAndSharedStagesAreIdenticalAcrossAllDotNetImages()
    {
        string? expected = null;
        string? expectedPath = null;

        foreach (var path in DotNetDockerfiles())
        {
            var text = File.ReadAllText(path).Replace("\r\n", "\n");
            var start = text.IndexOf(SharedStageStart, StringComparison.Ordinal);
            var end = text.IndexOf(ServiceStageStart, StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start, $"Не найден общий блок стадий в {path}");

            var block = text[start..end];

            Assert.Contains("id=mars-nuget-packages", block, StringComparison.Ordinal);
            Assert.Contains("dotnet restore shared.csproj", block, StringComparison.Ordinal);
            Assert.Contains("COPY --parents", block, StringComparison.Ordinal);
            Assert.Contains("docker/shared.csproj", block, StringComparison.Ordinal);

            var sharedProject = Path.Combine(RepoRoot(), "docker", "shared.csproj");
            Assert.True(File.Exists(sharedProject), $"Не найден {sharedProject}");
            var sharedProjectText = File.ReadAllText(sharedProject);
            Assert.Contains("src/MARS.Shared/*/*.csproj", sharedProjectText);
            Assert.Contains("src/MARS.Platform/*/*.csproj", sharedProjectText);
            Assert.Contains("src/*/MARS.*.Models*/*.csproj", sharedProjectText);

            if (expected is null)
            {
                expected = block;
                expectedPath = path;
            }
            else
            {
                Assert.True(
                    expected == block,
                    $"Общий restore/shared-блок разошёлся между {expectedPath} и {path}: "
                        + "BuildKit не сможет переиспользовать слой между образами."
                );
            }
        }
    }

    [Fact]
    public void DotNetImagesPublishOnceWithoutDoubleCompilation()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = File.ReadAllText(path);

            Assert.DoesNotContain("FROM build AS publish", text, StringComparison.Ordinal);
            Assert.DoesNotContain("-o /app/build", text, StringComparison.Ordinal);
            Assert.DoesNotContain("dotnet publish \"", text, StringComparison.Ordinal);

            var builds = Regex.Matches(text, @"\bdotnet build\b").Count;
            var publishes = Regex.Matches(text, @"\bdotnet publish\b").Count;

            Assert.True(
                builds == 1,
                $"{path}: ожидается одна общая dotnet build, найдено {builds}."
            );
            Assert.True(
                publishes == 1,
                $"{path}: ожидается один dotnet publish, найдено {publishes}."
            );
            Assert.Contains("dotnet publish ", text, StringComparison.Ordinal);
            Assert.Contains("--no-restore", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DotNetImagesUseNuGetCacheMounts()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = File.ReadAllText(path);

            var mounts = Regex
                .Matches(
                    text,
                    @"--mount=type=cache,target=/root/\.nuget/packages,id=mars-nuget-packages"
                )
                .Count;

            Assert.True(
                mounts >= 3,
                $"{path}: NuGet cache mount должен быть у restore, shared build и publish (найдено {mounts})."
            );
        }
    }

    [Fact]
    public void DotNetFinalStagesRunAsNonRoot()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = File.ReadAllText(path);
            var finalIndex = text.LastIndexOf("FROM base AS final", StringComparison.Ordinal);

            Assert.True(finalIndex >= 0, $"{path}: нет стадии final.");
            var finalStage = text[finalIndex..];

            Assert.Contains("USER $APP_UID", finalStage, StringComparison.Ordinal);
            Assert.DoesNotContain("dotnet/sdk", finalStage, StringComparison.Ordinal);
            Assert.DoesNotContain("USER root", finalStage, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ClientUiUsesYarnCacheMount()
    {
        var path = ClientUiImageWorkflowTests.FindRepositoryFile(
            "src",
            "MARS.ClientUi",
            "Dockerfile"
        );
        var text = File.ReadAllText(path);

        Assert.Contains(
            "--mount=type=cache,target=/root/.yarn/berry/cache",
            text,
            StringComparison.Ordinal
        );
    }
}
