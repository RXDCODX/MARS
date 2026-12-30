using System.Diagnostics;
using System.Text.Json;

namespace MARS.Gateway.Tests;

/// <summary>
/// Переиспользование неизменённых образов релиза: общий helper
/// scripts/release_images.py, решение по хэшу и метке, CI и локальные скрипты.
/// </summary>
public class ReleaseImageReuseTests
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

    private static (int ExitCode, string StdOut, string StdErr) RunPython(
        string root,
        string script,
        params string[] arguments
    )
    {
        var python = FindPython();
        Assert.True(python is not null, "Для проверки helper релиза нужен Python.");

        var startInfo = new ProcessStartInfo
        {
            FileName = python!,
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        startInfo.ArgumentList.Add(script);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo);
        Assert.True(process is not null, "Не удалось запустить Python.");

        var output = process!.StandardOutput.ReadToEnd().Trim();
        var error = process.StandardError.ReadToEnd().Trim();
        process.WaitForExit();

        return (process.ExitCode, output, error);
    }

    private static JsonDocument RunEvaluate(params string[] arguments)
    {
        var root = RepoRoot();
        var script = Path.Combine(root, "scripts", "release_images.py");
        var result = RunPython(root, script, ["evaluate", .. arguments]);

        Assert.True(
            result.ExitCode == 0,
            $"release_images.py evaluate завершился с кодом {result.ExitCode}: {result.StdErr}"
        );
        return JsonDocument.Parse(result.StdOut);
    }

    private static string RunHash(string root, string buildConfig)
    {
        var script = Path.Combine(RepoRoot(), "scripts", "release_images.py");
        var result = RunPython(
            root,
            script,
            ["hash", "--root", root, "--dockerfile", "Dockerfile", "--build-config", buildConfig]
        );

        Assert.True(
            result.ExitCode == 0,
            $"release_images.py hash завершился с кодом {result.ExitCode}: {result.StdErr}"
        );
        Assert.Matches("^[0-9a-f]{64}$", result.StdOut);
        return result.StdOut;
    }

    [Fact]
    public void Workflow_переиспользует_образ_по_хэшу_и_поддерживает_force_build()
    {
        var text = File.ReadAllText(
                ClientUiImageWorkflowTests.FindRepositoryFile(
                    ".github",
                    "workflows",
                    "release-microservices.yml"
                )
            )
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        Assert.Contains("force_build:", text, StringComparison.Ordinal);
        Assert.Contains("default: false", text, StringComparison.Ordinal);
        Assert.Contains("type: boolean", text, StringComparison.Ordinal);

        Assert.Contains("scripts/release_images.py", text, StringComparison.Ordinal);
        Assert.Contains("\n            prepare\n", text, StringComparison.Ordinal);
        Assert.Contains(
            "git describe --tags --abbrev=0 \"${RELEASE_TAG}^\"",
            text,
            StringComparison.Ordinal
        );
        Assert.Contains("--previous-tag \"$previous_tag\"", text, StringComparison.Ordinal);
        Assert.Contains("--mode remote", text, StringComparison.Ordinal);
        Assert.Contains(
            "FORCE_BUILD: ${{ inputs.force_build == true }}",
            text,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "MARS_BUILD_INPUTS_HASH=${{ steps.reuse.outputs.hash }}",
            text,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "if: steps.reuse.outputs.action != 'reuse'",
            text,
            StringComparison.Ordinal
        );
        Assert.Contains("\"reused\": reused == \"true\"", text, StringComparison.Ordinal);
        Assert.Contains("json.load(open('$f')).get('reused')", text, StringComparison.Ordinal);

        var buildx = text.IndexOf("Setup Buildx", StringComparison.Ordinal);
        var login = text.IndexOf("Login в GHCR", StringComparison.Ordinal);
        var reuse = text.IndexOf(
            "Переиспользовать образ прошлого релиза",
            StringComparison.Ordinal
        );

        Assert.True(buildx >= 0 && login > buildx, "Buildx должен настраиваться до логина в GHCR.");
        Assert.True(
            login > buildx && reuse > login,
            "Логин в GHCR должен идти до запроса образа прошлого релиза."
        );
    }

    [Fact]
    public void Helper_выбирает_reuse_только_при_совпадении_хэша_и_метки()
    {
        using var reuse = RunEvaluate(
            "--hash",
            "abc",
            "--previous-tag",
            "v1.0.0",
            "--source-label",
            "abc",
            "--source-digest",
            "sha256:source"
        );
        Assert.Equal("reuse", reuse.RootElement.GetProperty("action").GetString());
        Assert.Equal("hash-match", reuse.RootElement.GetProperty("reason").GetString());

        using var mismatch = RunEvaluate(
            "--hash",
            "abc",
            "--previous-tag",
            "v1.0.0",
            "--source-label",
            "old",
            "--source-digest",
            "sha256:source"
        );
        Assert.Equal("build", mismatch.RootElement.GetProperty("action").GetString());
        Assert.Equal("hash-mismatch", mismatch.RootElement.GetProperty("reason").GetString());

        using var noPrevious = RunEvaluate(
            "--hash",
            "abc",
            "--previous-tag",
            "",
            "--source-label",
            "abc",
            "--source-digest",
            "sha256:source"
        );
        Assert.Equal("build", noPrevious.RootElement.GetProperty("action").GetString());
        Assert.Equal("no-previous-tag", noPrevious.RootElement.GetProperty("reason").GetString());

        using var unavailable = RunEvaluate(
            "--hash",
            "abc",
            "--previous-tag",
            "v1.0.0",
            "--source-label",
            "abc",
            "--source-digest",
            ""
        );
        Assert.Equal("build", unavailable.RootElement.GetProperty("action").GetString());
        Assert.Equal(
            "previous-image-unavailable",
            unavailable.RootElement.GetProperty("reason").GetString()
        );

        using var forced = RunEvaluate(
            "--hash",
            "abc",
            "--previous-tag",
            "v1.0.0",
            "--source-label",
            "abc",
            "--source-digest",
            "sha256:source",
            "--force-build"
        );
        Assert.Equal("build", forced.RootElement.GetProperty("action").GetString());
        Assert.Equal("forced", forced.RootElement.GetProperty("reason").GetString());

        using var noHash = RunEvaluate(
            "--hash",
            "",
            "--previous-tag",
            "v1.0.0",
            "--source-label",
            "abc",
            "--source-digest",
            "sha256:source"
        );
        Assert.Equal("build", noHash.RootElement.GetProperty("action").GetString());
        Assert.Equal("no-hash", noHash.RootElement.GetProperty("reason").GetString());
    }

    [Fact]
    public void Prepare_откатывается_на_сборку_без_совпадения_или_при_force_build()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-release-reuse-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(root);

        try
        {
            var planPath = Path.Combine(root, "plan.json");
            File.WriteAllText(
                planPath,
                "{\"gateway\":{\"hash\":\"abc\",\"image\":\"mars-prod-gateway\"}}"
            );

            var script = Path.Combine(RepoRoot(), "scripts", "release_images.py");
            var forced = RunPython(
                root,
                script,
                [
                    "prepare",
                    "--root",
                    root,
                    "--service",
                    "gateway",
                    "--image",
                    "mars-test-gateway",
                    "--tag",
                    "v1.2.3",
                    "--short-sha",
                    "abc123",
                    "--mode",
                    "local",
                    "--plan",
                    planPath,
                    "--previous-tag",
                    "v1.2.2",
                    "--force-build",
                ]
            );
            Assert.True(
                forced.ExitCode == 0,
                $"prepare --force-build упал с кодом {forced.ExitCode}: {forced.StdErr}"
            );

            using var forcedJson = JsonDocument.Parse(forced.StdOut);
            Assert.Equal("build", forcedJson.RootElement.GetProperty("action").GetString());
            Assert.Equal("forced", forcedJson.RootElement.GetProperty("reason").GetString());
            Assert.Equal("abc", forcedJson.RootElement.GetProperty("hash").GetString());
            var tags = forcedJson.RootElement.GetProperty("target_tags");
            Assert.Contains(
                "mars-test-gateway:v1.2.3",
                tags.EnumerateArray().Select(item => item.GetString())
            );
            Assert.Contains(
                "mars-test-gateway:sha-abc123",
                tags.EnumerateArray().Select(item => item.GetString())
            );
            Assert.Contains(
                "mars-test-gateway:latest",
                tags.EnumerateArray().Select(item => item.GetString())
            );

            var missing = RunPython(
                root,
                script,
                [
                    "prepare",
                    "--root",
                    root,
                    "--service",
                    "gateway",
                    "--image",
                    "mars-test-gateway",
                    "--tag",
                    "v1.2.3",
                    "--short-sha",
                    "abc123",
                    "--mode",
                    "local",
                    "--plan",
                    planPath,
                    "--previous-tag",
                    "v1.2.2",
                ]
            );
            Assert.True(
                missing.ExitCode == 0,
                $"prepare без образа прошлого тега упал с кодом {missing.ExitCode}: {missing.StdErr}"
            );

            using var missingJson = JsonDocument.Parse(missing.StdOut);
            Assert.Equal("build", missingJson.RootElement.GetProperty("action").GetString());
            Assert.Equal(
                "previous-image-unavailable",
                missingJson.RootElement.GetProperty("reason").GetString()
            );

            var noPrevious = RunPython(
                root,
                script,
                [
                    "prepare",
                    "--root",
                    root,
                    "--service",
                    "gateway",
                    "--image",
                    "mars-test-gateway",
                    "--tag",
                    "local",
                    "--short-sha",
                    "abc123",
                    "--mode",
                    "local",
                    "--plan",
                    planPath,
                    "--previous-tag",
                    "",
                ]
            );
            Assert.True(noPrevious.ExitCode == 0);

            using var noPreviousJson = JsonDocument.Parse(noPrevious.StdOut);
            Assert.Equal("build", noPreviousJson.RootElement.GetProperty("action").GetString());
            Assert.Equal(
                "no-previous-tag",
                noPreviousJson.RootElement.GetProperty("reason").GetString()
            );
            Assert.DoesNotContain(
                "mars-test-gateway:latest",
                noPreviousJson.RootElement.GetProperty("target_tags").ToString()
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Prepare_пишет_ключи_GitHub_output_и_kv()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-release-reuse-kv-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(root);

        try
        {
            var planPath = Path.Combine(root, "plan.json");
            var outputPath = Path.Combine(root, "github-output.txt");
            File.WriteAllText(
                planPath,
                "{\"gateway\":{\"hash\":\"abc\",\"image\":\"mars-prod-gateway\"}}"
            );

            var script = Path.Combine(RepoRoot(), "scripts", "release_images.py");
            var result = RunPython(
                root,
                script,
                [
                    "prepare",
                    "--root",
                    root,
                    "--service",
                    "gateway",
                    "--image",
                    "mars-test-gateway",
                    "--tag",
                    "v1.2.3",
                    "--short-sha",
                    "abc123",
                    "--mode",
                    "local",
                    "--plan",
                    planPath,
                    "--previous-tag",
                    "v1.2.2",
                    "--force-build",
                    "--format",
                    "kv",
                    "--github-output",
                    outputPath,
                ]
            );
            Assert.True(
                result.ExitCode == 0,
                $"prepare --format kv упал с кодом {result.ExitCode}: {result.StdErr}"
            );
            Assert.Contains("action\tbuild", result.StdOut, StringComparison.Ordinal);
            Assert.Contains("reused\tfalse", result.StdOut, StringComparison.Ordinal);

            var githubOutput = File.ReadAllText(outputPath);
            Assert.Contains("action=build\n", githubOutput.Replace("\r\n", "\n"));
            Assert.Contains("hash=abc\n", githubOutput.Replace("\r\n", "\n"));
            Assert.Contains("reused=false\n", githubOutput.Replace("\r\n", "\n"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Хэш_не_зависит_от_релизных_VERSION_и_SHA()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-release-hash-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(root);

        try
        {
            File.WriteAllText(
                Path.Combine(root, "Dockerfile"),
                "FROM scratch\nCOPY file.txt /file.txt\n"
            );
            File.WriteAllText(Path.Combine(root, "file.txt"), "content");

            var first = RunHash(
                root,
                "{\"args\":{\"VERSION\":\"1.0.0\",\"SHA\":\"abc\",\"OTHER\":\"same\"}}"
            );
            var second = RunHash(
                root,
                "{\"args\":{\"VERSION\":\"2.0.0\",\"SHA\":\"def\",\"OTHER\":\"same\"}}"
            );
            var other = RunHash(
                root,
                "{\"args\":{\"VERSION\":\"1.0.0\",\"SHA\":\"abc\",\"OTHER\":\"changed\"}}"
            );

            Assert.Equal(first, second);
            Assert.NotEqual(first, other);

            var dockerInputs = Path.Combine(RepoRoot(), "scripts", "docker_inputs.py");
            var plain = RunPython(
                root,
                dockerInputs,
                ["hash", "--root", root, "--dockerfile", "Dockerfile"]
            );
            Assert.True(
                plain.ExitCode == 0,
                $"docker_inputs.py hash упал с кодом {plain.ExitCode}: {plain.StdErr}"
            );
            Assert.Equal(
                RunHash(root, "{\"args\":{\"VERSION\":\"1.0.0\",\"SHA\":\"abc\"}}"),
                plain.StdOut
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Скрипты_релиза_поддерживают_переиспользование_и_force_build()
    {
        var root = RepoRoot();
        var unix = File.ReadAllText(Path.Combine(root, "scripts", "unix", "release.sh"));
        var windows = File.ReadAllText(Path.Combine(root, "scripts", "windows", "release.ps1"));

        Assert.Contains("--force-build)", unix, StringComparison.Ordinal);
        Assert.Contains("force_build=\"yes\"", unix, StringComparison.Ordinal);
        Assert.Contains("release_images.py", unix, StringComparison.Ordinal);
        Assert.Contains("MARS_BUILD_INPUTS_HASH", unix, StringComparison.Ordinal);
        Assert.Contains("--mode", unix, StringComparison.Ordinal);

        Assert.Contains("[switch]$ForceBuild", windows, StringComparison.Ordinal);
        Assert.Contains("release_images.py", windows, StringComparison.Ordinal);
        Assert.Contains("MARS_BUILD_INPUTS_HASH", windows, StringComparison.Ordinal);
        Assert.Contains("--force-build", windows, StringComparison.Ordinal);
        Assert.Contains("\"--mode\", $mode", windows, StringComparison.Ordinal);
    }
}
