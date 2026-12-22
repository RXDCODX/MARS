using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MARS.Gateway.Tests;

/// <summary>
/// Инварианты Docker-сборки .NET-сервисов: общий restore/shared-слой,
/// кэш-маунты NuGet, отсутствие двойной компиляции и non-root финальный образ.
/// </summary>
public partial class DockerBuildCacheTests
{
    private const string SharedStageStart = "FROM mcr.microsoft.com/dotnet/sdk:11.0 AS sdk";
    private const string ServiceStageStart = "FROM shared AS publish";
    private const string FinalStageStart = "FROM base AS final";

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

    private static string Normalize(string text) => text.Replace("\r\n", "\n").Replace("\r", "\n");

    private static List<string> SourceDockerfiles()
    {
        var root = RepoRoot();

        return Directory
            .EnumerateFiles(Path.Combine(root, "src"), "Dockerfile", SearchOption.AllDirectories)
            .Where(path => !path.Contains("node_modules", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
    }

    private static List<string> DotNetDockerfiles()
    {
        var result = SourceDockerfiles()
            .Where(path =>
                File.ReadAllText(path).Contains("dotnet publish", StringComparison.Ordinal)
            )
            .ToList();

        Assert.NotEmpty(result);
        return result;
    }

    private static string BuildAndPublishStages(string text)
    {
        var start = text.IndexOf(SharedStageStart, StringComparison.Ordinal);
        var end = text.IndexOf(FinalStageStart, StringComparison.Ordinal);

        Assert.True(start >= 0 && end > start, "Не найдены стадии build/publish в Dockerfile.");
        return text[start..end];
    }

    private static List<string> RunInstructions(string text)
    {
        var normalized = Normalize(text).Replace("\\\n", " ");

        return normalized
            .Split('\n')
            .Where(line => line.StartsWith("RUN ", StringComparison.Ordinal))
            .ToList();
    }

    private static Dictionary<string, List<string>> ProjectReferences()
    {
        var root = RepoRoot();
        var map = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (
            var path in Directory
                .EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories)
                .Where(path =>
                    !path.Contains(
                        $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}",
                        StringComparison.Ordinal
                    )
                    && !path.Contains(
                        $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
                        StringComparison.Ordinal
                    )
                    && !path.Contains(
                        $"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}",
                        StringComparison.Ordinal
                    )
                )
        )
        {
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            var references = new List<string>();
            var document = XDocument.Load(path);

            foreach (
                var reference in document
                    .Descendants()
                    .Where(element => element.Name.LocalName == "ProjectReference")
            )
            {
                var include = reference.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(include))
                {
                    continue;
                }

                var fullPath = Path.GetFullPath(
                    Path.Combine(
                        Path.GetDirectoryName(path)!,
                        include
                            .Replace('\\', Path.DirectorySeparatorChar)
                            .Replace('/', Path.DirectorySeparatorChar)
                    )
                );
                references.Add(Path.GetRelativePath(root, fullPath).Replace('\\', '/'));
            }

            map[relative] = references;
        }

        return map;
    }

    private static HashSet<string> ProjectClosure(
        Dictionary<string, List<string>> map,
        string start
    )
    {
        Assert.True(map.ContainsKey(start), $"Проект не найден: {start}");

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        pending.Push(start);

        while (pending.Count > 0)
        {
            var current = pending.Pop();

            foreach (var reference in map[current])
            {
                Assert.True(map.ContainsKey(reference), $"Проект не найден: {reference}");
                if (seen.Add(reference))
                {
                    pending.Push(reference);
                }
            }
        }

        return seen;
    }

    private static bool MatchesSharedGlob(string path)
    {
        var parts = path.Split('/');
        if (
            parts.Length != 4
            || parts[0] != "src"
            || !parts[3].EndsWith(".csproj", StringComparison.Ordinal)
        )
        {
            return false;
        }

        if (parts[1] is "MARS.Shared" or "MARS.Platform")
        {
            return true;
        }

        if (parts[1] == "MARS.WaifuGacha" && parts[2] == "MARS.WaifuGacha.Domain")
        {
            return true;
        }

        return parts[2].StartsWith("MARS.", StringComparison.Ordinal)
            && parts[2].Contains(".Models", StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreAndSharedStagesAreIdenticalAcrossAllDotNetImages()
    {
        string? expected = null;
        string? expectedPath = null;

        foreach (var path in DotNetDockerfiles())
        {
            var text = Normalize(File.ReadAllText(path));
            var start = text.IndexOf(SharedStageStart, StringComparison.Ordinal);
            var end = text.IndexOf(ServiceStageStart, StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start, $"Не найден общий блок стадий в {path}");

            var block = text[start..end];

            Assert.Contains("id=mars-nuget-packages", block, StringComparison.Ordinal);
            Assert.Contains("dotnet restore shared.csproj", block, StringComparison.Ordinal);
            Assert.Contains("COPY --parents", block, StringComparison.Ordinal);
            Assert.Contains("docker/shared.csproj", block, StringComparison.Ordinal);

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
    public void SharedProjectCoversAllExternalDependenciesOfServices()
    {
        var sharedProjectPath = Path.Combine(RepoRoot(), "docker", "shared.csproj");
        Assert.True(File.Exists(sharedProjectPath), $"Не найден {sharedProjectPath}");

        var sharedProjectText = Normalize(File.ReadAllText(sharedProjectPath));
        Assert.Contains(
            "<EnableDefaultCompileItems>false</EnableDefaultCompileItems>",
            sharedProjectText,
            StringComparison.Ordinal
        );
        Assert.Contains("src/MARS.Shared/*/*.csproj", sharedProjectText, StringComparison.Ordinal);
        Assert.Contains(
            "src/MARS.Platform/*/*.csproj",
            sharedProjectText,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "src/*/MARS.*.Models*/*.csproj",
            sharedProjectText,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "src/MARS.WaifuGacha/MARS.WaifuGacha.Domain/*.csproj",
            sharedProjectText,
            StringComparison.Ordinal
        );

        var map = ProjectReferences();

        foreach (var dockerfile in DotNetDockerfiles())
        {
            var text = Normalize(File.ReadAllText(dockerfile));
            var match = Regex.Match(text, @"dotnet publish (\S+) -c Release");
            Assert.True(match.Success, $"{dockerfile}: не найден publish-проект.");

            var hostProject = match.Groups[1].Value;
            var publishStage = text[text.IndexOf(ServiceStageStart, StringComparison.Ordinal)..];
            var copiedRoots = Regex
                .Matches(publishStage, @"^COPY src/([^/]+)/", RegexOptions.Multiline)
                .Select(copied => $"src/{copied.Groups[1].Value}/")
                .ToList();

            Assert.NotEmpty(copiedRoots);
            Assert.Contains(
                copiedRoots,
                copiedRoot => hostProject.StartsWith(copiedRoot, StringComparison.Ordinal)
            );

            var closure = ProjectClosure(map, hostProject);

            var uncovered = closure
                .Where(dependency =>
                    !copiedRoots.Any(copiedRoot =>
                        dependency.StartsWith(copiedRoot, StringComparison.Ordinal)
                    ) && !MatchesSharedGlob(dependency)
                )
                .OrderBy(dependency => dependency, StringComparer.Ordinal)
                .ToList();

            Assert.True(
                uncovered.Count == 0,
                $"{dockerfile}: зависимости вне сервиса не покрыты docker/shared.csproj: "
                    + string.Join(", ", uncovered)
            );
        }
    }

    [Fact]
    public void DotNetBuildAndPublishStagesStayWithinLayerBudget()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = Normalize(File.ReadAllText(path));
            var stage = BuildAndPublishStages(text);
            var lines = stage.Split('\n');

            var copies = lines.Count(line => line.StartsWith("COPY ", StringComparison.Ordinal));
            var runs = lines.Count(line => line.StartsWith("RUN ", StringComparison.Ordinal));

            Assert.True(
                copies <= 6,
                $"{path}: COPY в build/publish {copies}, бюджет — не больше 6."
            );
            Assert.True(runs <= 5, $"{path}: RUN в build/publish {runs}, бюджет — не больше 5.");

            Assert.Equal(
                1,
                lines.Count(line => line == "COPY --parents src/*/*.csproj src/*/*/*.csproj ./")
            );

            var perProjectCopies = lines
                .Where(line =>
                    line.StartsWith("COPY ", StringComparison.Ordinal)
                    && !line.StartsWith("COPY --parents", StringComparison.Ordinal)
                    && line.Contains("src/", StringComparison.Ordinal)
                    && line.Contains(".csproj", StringComparison.Ordinal)
                )
                .ToList();

            Assert.True(
                perProjectCopies.Count == 0,
                $"{path}: поштучные COPY csproj возвращены: " + string.Join("; ", perProjectCopies)
            );
        }
    }

    [Fact]
    public void DotNetImagesPublishOnceWithoutDoubleCompilation()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = Normalize(File.ReadAllText(path));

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
    public void EveryDotNetRunUsesBothNuGetCacheMounts()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = Normalize(File.ReadAllText(path));
            var dotnetRuns = RunInstructions(text)
                .Where(run => Regex.IsMatch(run, @"\bdotnet\s+(restore|build|publish)\b"))
                .ToList();

            Assert.True(
                dotnetRuns.Count == 4,
                $"{path}: ожидается 4 RUN с dotnet (restore shared, build shared, restore сервиса, publish), найдено {dotnetRuns.Count}."
            );

            foreach (var run in dotnetRuns)
            {
                Assert.Contains(
                    "--mount=type=cache,target=/root/.nuget/packages,id=mars-nuget-packages",
                    run,
                    StringComparison.Ordinal
                );
                Assert.Contains(
                    "--mount=type=cache,target=/root/.local/share/NuGet,id=mars-nuget-http",
                    run,
                    StringComparison.Ordinal
                );
            }
        }
    }

    [Fact]
    public void VersionAndShaReachSharedAndPublishStages()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = Normalize(File.ReadAllText(path));
            var markerIndex = text.IndexOf(ServiceStageStart, StringComparison.Ordinal);

            Assert.True(markerIndex > 0, $"{path}: нет стадии publish.");

            var sharedStage = text[..markerIndex];
            var publishStage = text[(markerIndex + ServiceStageStart.Length)..];

            foreach (var stage in new[] { sharedStage, publishStage })
            {
                Assert.Contains("ARG VERSION=0.0.0-dev", stage, StringComparison.Ordinal);
                Assert.Contains("ARG SHA=", stage, StringComparison.Ordinal);
                Assert.Contains(
                    "-p:Version=$VERSION -p:SourceRevisionId=$SHA",
                    stage,
                    StringComparison.Ordinal
                );
            }
        }
    }

    [Fact]
    public void SourceDockerfilesUseBuildKitSyntaxAndFinalIsLastStage()
    {
        var dockerfiles = SourceDockerfiles();
        Assert.NotEmpty(dockerfiles);

        foreach (var path in dockerfiles)
        {
            var text = Normalize(File.ReadAllText(path));
            Assert.Equal("# syntax=docker/dockerfile:1", text.Split('\n', 2)[0]);

            if (!text.Contains("dotnet publish", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.Contains("COPY --parents", text, StringComparison.Ordinal);

            var finalIndex = text.LastIndexOf(FinalStageStart, StringComparison.Ordinal);
            Assert.True(finalIndex > 0, $"{path}: нет стадии final.");

            var finalStage = text[finalIndex..];
            Assert.DoesNotContain("\nFROM ", finalStage, StringComparison.Ordinal);
            Assert.DoesNotContain("dotnet/sdk", finalStage, StringComparison.Ordinal);
            Assert.Contains(
                "COPY --from=publish /app/publish",
                finalStage,
                StringComparison.Ordinal
            );
        }
    }

    [Fact]
    public void DockerfilesRecordBuildInputsHashLabel()
    {
        foreach (var path in SourceDockerfiles())
        {
            var text = Normalize(File.ReadAllText(path));
            var finalIndex = text.LastIndexOf(" AS final", StringComparison.Ordinal);

            Assert.True(finalIndex >= 0, $"{path}: нет стадии final.");
            var finalStage = text[finalIndex..];

            Assert.Contains("ARG MARS_BUILD_INPUTS_HASH=", finalStage, StringComparison.Ordinal);
            Assert.Contains(
                "LABEL mars.build.inputs=$MARS_BUILD_INPUTS_HASH",
                finalStage,
                StringComparison.Ordinal
            );
        }
    }

    [Fact]
    public void DotNetFinalStagesRunAsNonRoot()
    {
        foreach (var path in DotNetDockerfiles())
        {
            var text = Normalize(File.ReadAllText(path));
            var finalIndex = text.LastIndexOf(FinalStageStart, StringComparison.Ordinal);

            Assert.True(finalIndex >= 0, $"{path}: нет стадии final.");
            var finalStage = text[finalIndex..];

            Assert.Contains("USER $APP_UID", finalStage, StringComparison.Ordinal);
            Assert.DoesNotContain("dotnet/sdk", finalStage, StringComparison.Ordinal);
            Assert.DoesNotContain("USER root", finalStage, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DockerIgnoreExcludesSecretsAndBuildArtifacts()
    {
        var path = ClientUiImageWorkflowTests.FindRepositoryFile(".dockerignore");
        var lines = Normalize(File.ReadAllText(path))
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToList();

        string[] expected =
        [
            ".env*",
            "!.env*.example",
            ".git/",
            "**/obj/",
            "**/bin/",
            "**/node_modules/",
            "graphify-out/",
        ];

        foreach (var pattern in expected)
        {
            Assert.Contains(pattern, lines);
        }
    }

    [Fact]
    public void ClientUiInstallsDependenciesBeforeCopyingSources()
    {
        var path = ClientUiImageWorkflowTests.FindRepositoryFile(
            "src",
            "MARS.ClientUi",
            "Dockerfile"
        );
        var text = Normalize(File.ReadAllText(path));

        var manifestIndex = text.IndexOf(
            "COPY src/MARS.ClientUi/package.json",
            StringComparison.Ordinal
        );
        var installIndex = text.IndexOf("yarn install --immutable", StringComparison.Ordinal);
        var sourceIndex = text.IndexOf(
            "COPY [\"src/MARS.ClientUi/\", \"./\"]",
            StringComparison.Ordinal
        );

        Assert.True(
            manifestIndex >= 0 && installIndex > manifestIndex && sourceIndex > installIndex,
            "ClientUi: манифесты должны копироваться до yarn install, а исходники — после."
        );
        Assert.Contains(
            "--mount=type=cache,target=/root/.yarn/berry/cache",
            text,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "--mount=type=cache,target=/root/.cache/node/corepack",
            text,
            StringComparison.Ordinal
        );
        Assert.Contains("--immutable", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AptInstallUsesCacheMounts()
    {
        var mediaStoragePath = Path.Combine(RepoRoot(), "src", "MARS.MediaStorage", "Dockerfile");
        Assert.Contains(
            "apt-get install",
            Normalize(File.ReadAllText(mediaStoragePath)),
            StringComparison.Ordinal
        );

        foreach (var path in SourceDockerfiles())
        {
            var aptRuns = RunInstructions(File.ReadAllText(path))
                .Where(run => run.Contains("apt-get install", StringComparison.Ordinal))
                .ToList();

            foreach (var run in aptRuns)
            {
                Assert.Contains(
                    "--mount=type=cache,target=/var/cache/apt,sharing=locked",
                    run,
                    StringComparison.Ordinal
                );
                Assert.Contains(
                    "--mount=type=cache,target=/var/lib/apt,sharing=locked",
                    run,
                    StringComparison.Ordinal
                );
            }
        }
    }
}
