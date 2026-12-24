using System.Diagnostics;

namespace MARS.Gateway.Tests;

/// <summary>
/// Проверки scripts/docker_inputs.py: хэш входов Dockerfile стабилен без
/// изменений, меняется от правки нужных файлов и не реагирует на
/// игнорируемые .dockerignore артефакты.
/// </summary>
public class DockerBuildInputsTests
{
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

    private static string? FindPython()
    {
        foreach (var candidate in new[] { "python3", "python" })
        {
            try
            {
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo(candidate, "--version")
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                    },
                };

                process.Start();
                process.WaitForExit(10_000);

                if (process.ExitCode == 0)
                {
                    return candidate;
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Пробуем следующий кандидат.
            }
        }

        return null;
    }

    private static string RunHash(string root, params string[] extraArguments)
    {
        var python = FindPython();
        Assert.True(python is not null, "Для проверки docker_inputs.py нужен Python.");

        var startInfo = new ProcessStartInfo
        {
            FileName = python!,
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        startInfo.ArgumentList.Add(Path.Combine(RepoRoot(), "scripts", "docker_inputs.py"));
        startInfo.ArgumentList.Add("hash");
        startInfo.ArgumentList.Add("--root");
        startInfo.ArgumentList.Add(root);
        startInfo.ArgumentList.Add("--dockerfile");
        startInfo.ArgumentList.Add("Dockerfile");

        foreach (var argument in extraArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo);
        Assert.True(process is not null, "Не удалось запустить docker_inputs.py.");

        var output = process!.StandardOutput.ReadToEnd().Trim();
        var error = process.StandardError.ReadToEnd().Trim();
        process.WaitForExit();

        Assert.True(
            process.ExitCode == 0,
            $"docker_inputs.py завершился с кодом {process.ExitCode}: {error}"
        );
        Assert.Matches("^[0-9a-f]{64}$", output);
        return output;
    }

    private static string CreateFixture()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-docker-inputs-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(Path.Combine(root, "src", "MARS.Alerts", "MARS.Alerts.Models"));
        Directory.CreateDirectory(Path.Combine(root, "src", "Service", "obj"));

        File.WriteAllText(
            Path.Combine(root, "Dockerfile"),
            "FROM scratch\n"
                + "COPY --parents src/*/MARS.*.Models*/ ./\n"
                + "COPY [\"src/Service/file.txt\", \"/app/\"]\n"
        );
        File.WriteAllText(Path.Combine(root, ".dockerignore"), "**/obj/\n*.log\n");
        File.WriteAllText(
            Path.Combine(root, "src", "MARS.Alerts", "MARS.Alerts.Models", "model.txt"),
            "model"
        );
        File.WriteAllText(Path.Combine(root, "src", "Service", "file.txt"), "service");
        File.WriteAllText(Path.Combine(root, "src", "Service", "obj", "ignored.txt"), "ignored");

        return root;
    }

    [Fact]
    public void HashIsStableAndTracksCopyInputsIgnoringDockerIgnore()
    {
        var root = CreateFixture();

        try
        {
            var first = RunHash(root);
            var second = RunHash(root);
            Assert.Equal(first, second);

            File.WriteAllText(
                Path.Combine(root, "src", "Service", "obj", "ignored.txt"),
                "changed ignored"
            );
            Assert.Equal(first, RunHash(root));

            File.WriteAllText(
                Path.Combine(root, "src", "MARS.Alerts", "MARS.Alerts.Models", "model.txt"),
                "changed model"
            );
            var afterShared = RunHash(root);
            Assert.NotEqual(first, afterShared);

            File.WriteAllText(Path.Combine(root, "src", "Service", "file.txt"), "changed service");
            Assert.NotEqual(afterShared, RunHash(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateProjectFixture()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-docker-inputs-graph-" + Guid.NewGuid().ToString("N")
        );

        void WriteProject(string project, string references = "")
        {
            var directory = Path.Combine(root, project.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(directory);
            var name = project.Split('/')[^1];
            File.WriteAllText(
                Path.Combine(directory, name + ".csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
                    + (references.Length == 0 ? "" : $"  <ItemGroup>{references}</ItemGroup>\n")
                    + "</Project>\n"
            );
        }

        WriteProject("src/MARS.Shared/MARS.Shared.Constants");
        WriteProject("src/MARS.Shared/MARS.Shared.Contracts.A");
        WriteProject("src/MARS.Shared/MARS.Shared.Contracts.B");
        WriteProject(
            "src/ServiceA",
            "<ProjectReference Include=\"../MARS.Shared/MARS.Shared.Contracts.A/MARS.Shared.Contracts.A.csproj\" />"
        );

        File.WriteAllText(
            Path.Combine(root, "Dockerfile"),
            "FROM scratch\n"
                + "COPY --parents src/MARS.Shared/ src/ServiceA/ ./\n"
                + "RUN dotnet publish src/ServiceA/ServiceA.csproj -c Release\n"
        );

        File.WriteAllText(
            Path.Combine(root, "src", "MARS.Shared", "MARS.Shared.Constants", "constants.txt"),
            "constants"
        );
        File.WriteAllText(
            Path.Combine(root, "src", "MARS.Shared", "MARS.Shared.Contracts.A", "a.txt"),
            "contract a"
        );
        File.WriteAllText(
            Path.Combine(root, "src", "MARS.Shared", "MARS.Shared.Contracts.B", "b.txt"),
            "contract b"
        );
        File.WriteAllText(Path.Combine(root, "src", "ServiceA", "service.txt"), "service");

        return root;
    }

    [Fact]
    public void HashDependsOnlyOnServiceProjectClosure()
    {
        var root = CreateProjectFixture();

        try
        {
            var baseHash = RunHash(root);

            File.WriteAllText(
                Path.Combine(root, "src", "MARS.Shared", "MARS.Shared.Contracts.B", "b.txt"),
                "changed unrelated contract"
            );
            Assert.Equal(baseHash, RunHash(root));

            File.WriteAllText(
                Path.Combine(root, "src", "MARS.Shared", "MARS.Shared.Contracts.A", "a.txt"),
                "changed dependency"
            );
            var afterDependency = RunHash(root);
            Assert.NotEqual(baseHash, afterDependency);

            File.WriteAllText(
                Path.Combine(root, "src", "MARS.Shared", "MARS.Shared.Constants", "constants.txt"),
                "changed implicit dependency"
            );
            var afterConstants = RunHash(root);
            Assert.NotEqual(afterDependency, afterConstants);

            File.WriteAllText(
                Path.Combine(root, "src", "ServiceA", "service.txt"),
                "changed service"
            );
            Assert.NotEqual(afterConstants, RunHash(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void HashIncludesDockerfileAndBuildConfig()
    {
        var root = CreateFixture();

        try
        {
            var baseHash = RunHash(root);
            var withConfig = RunHash(root, "--build-config", "{\"target\":\"final\"}");
            var withOtherConfig = RunHash(root, "--build-config", "{\"target\":\"other\"}");

            Assert.NotEqual(baseHash, withConfig);
            Assert.NotEqual(withConfig, withOtherConfig);

            File.AppendAllText(Path.Combine(root, "Dockerfile"), "# comment\n");
            Assert.NotEqual(withConfig, RunHash(root, "--build-config", "{\"target\":\"final\"}"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
