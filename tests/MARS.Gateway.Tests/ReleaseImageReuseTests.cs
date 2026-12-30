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
    ) => RunPython(root, script, null, arguments);

    private static (int ExitCode, string StdOut, string StdErr) RunPython(
        string root,
        string script,
        IReadOnlyDictionary<string, string>? environment,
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

        if (environment is not null)
        {
            foreach (var (key, value) in environment)
            {
                startInfo.Environment[key] = value;
            }
        }

        using var process = Process.Start(startInfo);
        Assert.True(process is not null, "Не удалось запустить Python.");

        var outputTask = process!.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        process.WaitForExit();

        return (
            process.ExitCode,
            outputTask.GetAwaiter().GetResult().Trim(),
            errorTask.GetAwaiter().GetResult().Trim()
        );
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

    private static string StepBlock(string workflow, string stepName)
    {
        var lines = workflow.Split('\n');
        var marker = $"      - name: {stepName}";
        var start = Array.FindIndex(lines, line => line == marker);

        Assert.True(start >= 0, $"В workflow нет шага `{stepName}`.");

        var end = start + 1;

        while (
            end < lines.Length && !lines[end].StartsWith("      - name:", StringComparison.Ordinal)
        )
        {
            end++;
        }

        return string.Join('\n', lines[start..end]);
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
        Assert.Contains(
            "git describe --tags --abbrev=0 \"${RELEASE_TAG}^\"",
            text,
            StringComparison.Ordinal
        );
        Assert.Contains("\"reused\": reused == \"true\"", text, StringComparison.Ordinal);
        Assert.Contains("json.load(open('$f')).get('reused')", text, StringComparison.Ordinal);

        var reuseStep = StepBlock(text, "Переиспользовать образ прошлого релиза");
        Assert.Contains("id: reuse", reuseStep, StringComparison.Ordinal);
        Assert.Contains(
            "FORCE_BUILD: ${{ inputs.force_build == true }}",
            reuseStep,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "if [ \"$FORCE_BUILD\" = \"true\" ]; then",
            reuseStep,
            StringComparison.Ordinal
        );
        Assert.Contains("args+=(--force-build)", reuseStep, StringComparison.Ordinal);
        Assert.Contains("prepare", reuseStep, StringComparison.Ordinal);
        Assert.Contains("--mode remote", reuseStep, StringComparison.Ordinal);
        Assert.Contains("--previous-tag \"$previous_tag\"", reuseStep, StringComparison.Ordinal);
        Assert.Contains("--format kv", reuseStep, StringComparison.Ordinal);
        Assert.Contains("--github-output \"$GITHUB_OUTPUT\"", reuseStep, StringComparison.Ordinal);
        Assert.Contains(
            "python3 scripts/release_images.py \"${args[@]}\"",
            reuseStep,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("docker/build-push-action", reuseStep, StringComparison.Ordinal);

        var pushStep = StepBlock(text, "Собрать и запушить образ");
        Assert.Contains("id: push", pushStep, StringComparison.Ordinal);
        Assert.Contains(
            "if: steps.reuse.outputs.action != 'reuse'",
            pushStep,
            StringComparison.Ordinal
        );
        Assert.Contains("uses: docker/build-push-action@v6", pushStep, StringComparison.Ordinal);
        Assert.Contains(
            "MARS_BUILD_INPUTS_HASH=${{ steps.reuse.outputs.hash }}",
            pushStep,
            StringComparison.Ordinal
        );

        var buildx = text.IndexOf("Setup Buildx", StringComparison.Ordinal);
        var login = text.IndexOf("Login в GHCR", StringComparison.Ordinal);
        var reuse = text.IndexOf("id: reuse", StringComparison.Ordinal);
        var push = text.IndexOf("id: push", StringComparison.Ordinal);

        Assert.True(buildx >= 0 && login > buildx, "Buildx должен настраиваться до логина в GHCR.");
        Assert.True(
            login > buildx && reuse > login,
            "Логин в GHCR должен идти до запроса образа прошлого релиза."
        );
        Assert.True(push > reuse, "Шаг сборки должен идти после выбора переиспользования.");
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
        using var fixture = new FakeReleaseFixture();

        var forced = fixture.Prepare(
            "--mode",
            "local",
            "--previous-tag",
            "v1.2.2",
            "--force-build"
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

        var missing = fixture.Prepare("--mode", "local", "--previous-tag", "v1.2.2");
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

        var noPrevious = fixture.Prepare("--mode", "local", "--tag", "local", "--previous-tag", "");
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

    [Fact]
    public void Prepare_пишет_ключи_GitHub_output_и_kv()
    {
        using var fixture = new FakeReleaseFixture();
        var outputPath = Path.Combine(fixture.Root, "github-output.txt");
        var result = fixture.Prepare(
            "--mode",
            "local",
            "--previous-tag",
            "v1.2.2",
            "--force-build",
            "--format",
            "kv",
            "--github-output",
            outputPath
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

    [Fact]
    public void Prepare_remote_переиспользует_образ_и_перетегирует_digest()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "remote": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "digest": "sha256:source",
                  "style": "index"
                }
              }
            }
            """
        );
        var outputPath = Path.Combine(fixture.Root, "github-output.txt");

        var result = fixture.Prepare(
            "--mode",
            "remote",
            "--previous-tag",
            "v1.2.2",
            "--format",
            "kv",
            "--github-output",
            outputPath
        );

        Assert.True(result.ExitCode == 0, $"prepare remote упал: {result.StdErr}");
        Assert.Contains("action\treuse", result.StdOut, StringComparison.Ordinal);
        Assert.Contains("reused\ttrue", result.StdOut, StringComparison.Ordinal);
        Assert.Contains("digest\tsha256:source", result.StdOut, StringComparison.Ordinal);
        Assert.Contains("source_digest\tsha256:source", result.StdOut, StringComparison.Ordinal);
        Assert.Contains(
            "source_tag\tmars-test-gateway:v1.2.2",
            result.StdOut,
            StringComparison.Ordinal
        );

        var githubOutput = File.ReadAllText(outputPath).Replace("\r\n", "\n");
        Assert.Contains("action=reuse\n", githubOutput);
        Assert.Contains("reused=true\n", githubOutput);
        Assert.Contains("digest=sha256:source\n", githubOutput);
        Assert.Contains("source_tag=mars-test-gateway:v1.2.2\n", githubOutput);

        var calls = fixture.Calls();
        Assert.Contains(
            calls,
            call =>
                call.Contains("\"create\"", StringComparison.Ordinal)
                && call.Contains("mars-test-gateway@sha256:source", StringComparison.Ordinal)
                && call.Contains("--prefer-index=false", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(
            calls,
            call => call.Contains("{{.Manifest.Digest}}", StringComparison.Ordinal)
        );
        Assert.All(
            calls.Where(call => call.Contains("\"inspect\"", StringComparison.Ordinal)),
            call => Assert.Contains("{{json .}}", call, StringComparison.Ordinal)
        );

        using var state = fixture.ReadState();
        var remote = state.RootElement.GetProperty("remote");
        foreach (
            var tag in new[]
            {
                "mars-test-gateway:v1.2.3",
                "mars-test-gateway:sha-abc123",
                "mars-test-gateway:latest",
            }
        )
        {
            Assert.Equal(
                "sha256:source",
                remote.GetProperty(tag).GetProperty("digest").GetString()
            );
        }
    }

    [Theory]
    [InlineData("single")]
    [InlineData("index")]
    [InlineData("upper")]
    public void Inspect_remote_читает_single_manifest_OCI_index_и_старый_JSON(string style)
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            $$"""
            {
              "remote": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "digest": "sha256:source",
                  "style": "{{style}}"
                }
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "remote", "--previous-tag", "v1.2.2");

        Assert.True(result.ExitCode == 0, $"prepare remote упал: {result.StdErr}");
        using var json = JsonDocument.Parse(result.StdOut);
        Assert.Equal("reuse", json.RootElement.GetProperty("action").GetString());
        Assert.Equal("sha256:source", json.RootElement.GetProperty("digest").GetString());

        var calls = fixture.Calls();
        Assert.All(
            calls.Where(call => call.Contains("\"inspect\"", StringComparison.Ordinal)),
            call => Assert.Contains("{{json .}}", call, StringComparison.Ordinal)
        );
        Assert.DoesNotContain(
            calls,
            call => call.Contains("{{.Manifest.Digest}}", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Inspect_remote_не_принимает_человекочитаемый_ответ_за_digest()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "remote": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "digest": "sha256:source",
                  "style": "human"
                }
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "remote", "--previous-tag", "v1.2.2");

        Assert.True(result.ExitCode == 0, $"prepare remote упал: {result.StdErr}");
        using var json = JsonDocument.Parse(result.StdOut);
        Assert.Equal("build", json.RootElement.GetProperty("action").GetString());
        Assert.Equal(
            "previous-image-unavailable",
            json.RootElement.GetProperty("reason").GetString()
        );
        Assert.False(json.RootElement.GetProperty("reused").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("digest").ValueKind);
        Assert.DoesNotContain(
            fixture.Calls(),
            call => call.Contains("\"create\"", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Prepare_remote_откатывается_на_сборку_если_теги_не_изменились()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "remote": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "digest": "sha256:source",
                  "style": "index"
                }
              },
              "remote_create": {
                "fail_before_mutate": true
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "remote", "--previous-tag", "v1.2.2");

        Assert.True(result.ExitCode == 0, $"prepare remote упал: {result.StdErr}");
        using var json = JsonDocument.Parse(result.StdOut);
        Assert.Equal("build", json.RootElement.GetProperty("action").GetString());
        Assert.StartsWith(
            "retag-failed:",
            json.RootElement.GetProperty("reason").GetString(),
            StringComparison.Ordinal
        );
        Assert.False(json.RootElement.GetProperty("reused").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("digest").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("source_digest").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("source_image_id").ValueKind);
    }

    [Fact]
    public void Prepare_remote_возвращает_код_3_если_проверка_digest_не_прошла()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "remote": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "digest": "sha256:source",
                  "style": "index"
                }
              },
              "remote_create": {
                "mutate_digest": "sha256:wrong"
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "remote", "--previous-tag", "v1.2.2");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal("", result.StdOut);
        Assert.Contains("проверка не прошла", result.StdErr, StringComparison.Ordinal);
        Assert.Contains(
            fixture.Calls(),
            call => call.Contains("\"create\"", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Prepare_remote_возвращает_код_3_при_ошибке_после_изменения_тега()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "remote": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "digest": "sha256:source",
                  "style": "index"
                }
              },
              "remote_create": {
                "fail_after_first": true
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "remote", "--previous-tag", "v1.2.2");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal("", result.StdOut);
        Assert.Contains("изменило теги", result.StdErr, StringComparison.Ordinal);

        using var state = fixture.ReadState();
        Assert.Equal(
            "sha256:source",
            state
                .RootElement.GetProperty("remote")
                .GetProperty("mars-test-gateway:v1.2.3")
                .GetProperty("digest")
                .GetString()
        );
    }

    [Fact]
    public void Prepare_local_переиспользует_локальный_образ()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "local": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "id": "sha256:local"
                }
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "local", "--previous-tag", "v1.2.2");

        Assert.True(result.ExitCode == 0, $"prepare local упал: {result.StdErr}");
        using var json = JsonDocument.Parse(result.StdOut);
        Assert.Equal("reuse", json.RootElement.GetProperty("action").GetString());
        Assert.True(json.RootElement.GetProperty("reused").GetBoolean());
        Assert.Equal("sha256:local", json.RootElement.GetProperty("digest").GetString());
        Assert.Equal("sha256:local", json.RootElement.GetProperty("source_image_id").GetString());

        Assert.Contains(
            fixture.Calls(),
            call =>
                call.Contains("\"tag\"", StringComparison.Ordinal)
                && call.Contains("mars-test-gateway:v1.2.2", StringComparison.Ordinal)
        );

        using var state = fixture.ReadState();
        var local = state.RootElement.GetProperty("local");
        foreach (
            var tag in new[]
            {
                "mars-test-gateway:v1.2.3",
                "mars-test-gateway:sha-abc123",
                "mars-test-gateway:latest",
            }
        )
        {
            Assert.Equal("sha256:local", local.GetProperty(tag).GetProperty("id").GetString());
        }
    }

    [Fact]
    public void Prepare_local_откатывается_на_сборку_при_ошибке_tag_без_изменений()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "local": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "id": "sha256:local"
                }
              },
              "local_tag": {
                "fail_on_target": "mars-test-gateway:v1.2.3"
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "local", "--previous-tag", "v1.2.2");

        Assert.True(result.ExitCode == 0, $"prepare local упал: {result.StdErr}");
        using var json = JsonDocument.Parse(result.StdOut);
        Assert.Equal("build", json.RootElement.GetProperty("action").GetString());
        Assert.StartsWith(
            "retag-failed:",
            json.RootElement.GetProperty("reason").GetString(),
            StringComparison.Ordinal
        );
        Assert.False(json.RootElement.GetProperty("reused").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("digest").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("source_digest").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("source_image_id").ValueKind);
    }

    [Fact]
    public void Prepare_local_возвращает_код_3_при_частичном_перетегировании()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "local": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "id": "sha256:local"
                }
              },
              "local_tag": {
                "fail_on_target": "mars-test-gateway:sha-abc123"
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "local", "--previous-tag", "v1.2.2");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal("", result.StdOut);
        Assert.Contains("изменило теги", result.StdErr, StringComparison.Ordinal);

        using var state = fixture.ReadState();
        Assert.Equal(
            "sha256:local",
            state
                .RootElement.GetProperty("local")
                .GetProperty("mars-test-gateway:v1.2.3")
                .GetProperty("id")
                .GetString()
        );
    }

    [Fact]
    public void Prepare_local_возвращает_код_3_если_ID_образа_не_совпал()
    {
        using var fixture = new FakeReleaseFixture();
        fixture.WriteState(
            """
            {
              "local": {
                "mars-test-gateway:v1.2.2": {
                  "label": "abc",
                  "id": "sha256:local"
                }
              },
              "local_tag": {
                "mutate_id": "sha256:wrong"
              }
            }
            """
        );

        var result = fixture.Prepare("--mode", "local", "--previous-tag", "v1.2.2");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal("", result.StdOut);
        Assert.Contains("проверка не прошла", result.StdErr, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_previous_tag_берёт_тег_перед_релизным_или_HEAD()
    {
        using (var fixture = new FakeReleaseFixture())
        {
            fixture.WriteState(
                """
                {
                  "git": {
                    "tags": ["v1.2.2", "v1.2.3"],
                    "describe": {
                      "v1.2.3": "v1.2.2",
                      "HEAD": "v1.2.0"
                    }
                  }
                }
                """
            );

            var result = fixture.Prepare("--mode", "local");
            Assert.True(result.ExitCode == 0, $"prepare упал: {result.StdErr}");
            using var json = JsonDocument.Parse(result.StdOut);
            Assert.Equal("v1.2.2", json.RootElement.GetProperty("previous_tag").GetString());
            Assert.Contains(
                fixture.Calls(),
                call =>
                    call.Contains("\"rev-parse\"", StringComparison.Ordinal)
                    && call.Contains("refs/tags/v1.2.3", StringComparison.Ordinal)
            );
            Assert.Contains(
                fixture.Calls(),
                call =>
                    call.Contains("\"describe\"", StringComparison.Ordinal)
                    && call.Contains("v1.2.3", StringComparison.Ordinal)
            );
        }

        using (var fixture = new FakeReleaseFixture())
        {
            fixture.WriteState(
                """
                {
                  "git": {
                    "tags": ["v1.2.2"],
                    "describe": {
                      "HEAD": "v1.2.0"
                    }
                  }
                }
                """
            );

            var result = fixture.Prepare("--mode", "local");
            Assert.True(result.ExitCode == 0, $"prepare упал: {result.StdErr}");
            using var json = JsonDocument.Parse(result.StdOut);
            Assert.Equal("v1.2.0", json.RootElement.GetProperty("previous_tag").GetString());
            Assert.Contains(
                fixture.Calls(),
                call =>
                    call.Contains("\"describe\"", StringComparison.Ordinal)
                    && call.Contains("HEAD", StringComparison.Ordinal)
            );
            Assert.DoesNotContain(
                fixture.Calls(),
                call =>
                    call.Contains("\"describe\"", StringComparison.Ordinal)
                    && call.Contains("v1.2.3", StringComparison.Ordinal)
            );
        }

        using (var fixture = new FakeReleaseFixture())
        {
            fixture.WriteState(
                """
                {
                  "git": {
                    "tags": [],
                    "describe": {}
                  }
                }
                """
            );

            var result = fixture.Prepare("--mode", "local");
            Assert.True(result.ExitCode == 0, $"prepare упал: {result.StdErr}");
            using var json = JsonDocument.Parse(result.StdOut);
            Assert.Equal(
                JsonValueKind.Null,
                json.RootElement.GetProperty("previous_tag").ValueKind
            );
            Assert.Equal("build", json.RootElement.GetProperty("action").GetString());
            Assert.Equal("no-previous-tag", json.RootElement.GetProperty("reason").GetString());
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
        Assert.Contains("--mode", unix, StringComparison.Ordinal);
        Assert.Contains(
            "decision_action=\"$(decision_field action)\"",
            unix,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain(
            "\n    action=\"$(decision_field action)\"",
            unix,
            StringComparison.Ordinal
        );

        var unixReuse = unix.IndexOf(
            "if [ \"$decision_action\" = \"reuse\" ]; then",
            StringComparison.Ordinal
        );
        var unixBuild = unix.IndexOf("arguments=(build", StringComparison.Ordinal);
        Assert.True(
            unixReuse >= 0 && unixBuild > unixReuse,
            "В release.sh нет ветки reuse перед сборкой."
        );
        var unixReuseBlock = unix[unixReuse..unixBuild];
        Assert.Contains("continue", unixReuseBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("--build-arg", unixReuseBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("run docker", unixReuseBlock, StringComparison.Ordinal);
        Assert.Contains(
            "arguments+=(--build-arg \"MARS_BUILD_INPUTS_HASH=$decision_hash\")",
            unix[unixBuild..],
            StringComparison.Ordinal
        );

        Assert.Contains("[switch]$ForceBuild", windows, StringComparison.Ordinal);
        Assert.Contains("release_images.py", windows, StringComparison.Ordinal);
        Assert.Contains("--force-build", windows, StringComparison.Ordinal);
        Assert.Contains("\"--mode\", $mode", windows, StringComparison.Ordinal);

        var windowsReuse = windows.IndexOf(
            "if ($decision.action -eq \"reuse\")",
            StringComparison.Ordinal
        );
        var windowsBuild = windows.IndexOf("$arguments = @(", StringComparison.Ordinal);
        Assert.True(
            windowsReuse >= 0 && windowsBuild > windowsReuse,
            "В release.ps1 нет ветки reuse перед сборкой."
        );
        var windowsReuseBlock = windows[windowsReuse..windowsBuild];
        Assert.Contains("continue", windowsReuseBlock, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "MARS_BUILD_INPUTS_HASH",
            windowsReuseBlock,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "MARS_BUILD_INPUTS_HASH=$($decision.hash)",
            windows[windowsBuild..],
            StringComparison.Ordinal
        );
    }

    private sealed class FakeReleaseFixture : IDisposable
    {
        private readonly string _python;

        public FakeReleaseFixture(string hash = "abc")
        {
            _python =
                FindPython()
                ?? throw new InvalidOperationException("Для проверки helper релиза нужен Python.");
            Root = Path.Combine(
                Path.GetTempPath(),
                "mars-release-reuse-" + Guid.NewGuid().ToString("N")
            );
            FakeBin = Path.Combine(Root, "bin");
            Directory.CreateDirectory(FakeBin);
            StatePath = Path.Combine(Root, "state.json");
            LogPath = Path.Combine(Root, "calls.log");
            PlanPath = Path.Combine(Root, "plan.json");
            File.WriteAllText(
                PlanPath,
                $"{{\"gateway\":{{\"hash\":\"{hash}\",\"image\":\"mars-test-gateway\"}}}}"
            );
            WriteFakeTools();
            WriteState("{}");
        }

        public string Root { get; }
        public string FakeBin { get; }
        public string StatePath { get; }
        public string LogPath { get; }
        public string PlanPath { get; }

        public void WriteState(string json) => File.WriteAllText(StatePath, json);

        public JsonDocument ReadState() => JsonDocument.Parse(File.ReadAllText(StatePath));

        public IReadOnlyList<string> Calls() =>
            File.Exists(LogPath) ? File.ReadAllLines(LogPath) : [];

        public (int ExitCode, string StdOut, string StdErr) Prepare(params string[] extraArguments)
        {
            var arguments = new List<string>
            {
                "prepare",
                "--root",
                Root,
                "--service",
                "gateway",
                "--image",
                "mars-test-gateway",
                "--tag",
                "v1.2.3",
                "--short-sha",
                "abc123",
                "--plan",
                PlanPath,
            };
            arguments.AddRange(extraArguments);
            var environment = new Dictionary<string, string>
            {
                ["PATH"] =
                    FakeBin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["MARS_FAKE_TOOL_STATE"] = StatePath,
                ["MARS_FAKE_TOOL_LOG"] = LogPath,
            };

            return RunPython(
                Root,
                Path.Combine(RepoRoot(), "scripts", "release_images.py"),
                environment,
                arguments.ToArray()
            );
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch (IOException)
            {
                // Временный каталог уберёт система.
            }
            catch (UnauthorizedAccessException)
            {
                // Временный каталог уберёт система.
            }
        }

        private void WriteFakeTools()
        {
            var fakeTool = Path.Combine(Root, "fake_tool.py");
            File.WriteAllText(fakeTool, FakeToolPython.ReplaceLineEndings("\n"));

            foreach (var tool in new[] { "docker", "git" })
            {
                if (OperatingSystem.IsWindows())
                {
                    var wrapper = Path.Combine(FakeBin, tool + ".cmd");
                    File.WriteAllText(
                        wrapper,
                        $"@echo off\r\n\"{_python}\" \"{fakeTool}\" {tool} %*\r\nexit /b %ERRORLEVEL%\r\n"
                    );
                }
                else
                {
                    var wrapper = Path.Combine(FakeBin, tool);
                    File.WriteAllText(
                        wrapper,
                        $"#!/bin/sh\nexec \"{_python}\" \"{fakeTool}\" {tool} \"$@\"\n"
                    );
                    File.SetUnixFileMode(
                        wrapper,
                        UnixFileMode.UserRead
                            | UnixFileMode.UserWrite
                            | UnixFileMode.UserExecute
                            | UnixFileMode.GroupRead
                            | UnixFileMode.GroupExecute
                            | UnixFileMode.OtherRead
                            | UnixFileMode.OtherExecute
                    );
                }
            }
        }
    }

    private const string FakeToolPython = """
        import json
        import os
        import sys


        def load_state(path):
            with open(path, encoding="utf-8") as stream:
                return json.load(stream)


        def save_state(path, state):
            with open(path, "w", encoding="utf-8", newline="\n") as stream:
                json.dump(state, stream, ensure_ascii=False)


        def log_call(log_path, tool, args):
            if not log_path:
                return
            with open(log_path, "a", encoding="utf-8", newline="\n") as stream:
                stream.write(json.dumps([tool, *args], ensure_ascii=False) + "\n")


        def remote_json(entry, ref):
            style = entry.get("style", "index")
            label = entry.get("label", "")
            digest = entry.get("digest", "")

            if style == "human":
                return (
                    f"Name:      {ref}\n"
                    "MediaType: application/vnd.oci.image.index.v1+json\n"
                    f"Digest:    {digest}\n"
                )

            if style == "single":
                payload = {
                    "name": ref,
                    "manifest": {
                        "mediaType": "application/vnd.oci.image.manifest.v1+json",
                        "digest": digest,
                        "size": 1234,
                        "config": {
                            "mediaType": "application/vnd.oci.image.config.v1+json",
                            "digest": "sha256:config",
                            "size": 456,
                        },
                        "layers": [],
                    },
                    "image": {"config": {"Labels": {"mars.build.inputs": label}}},
                }
            elif style == "upper":
                payload = {
                    "Name": ref,
                    "Manifest": {
                        "MediaType": "application/vnd.oci.image.index.v1+json",
                        "Digest": digest,
                        "Size": 2048,
                    },
                    "Image": {"Config": {"Labels": {"mars.build.inputs": label}}},
                }
            else:
                payload = {
                    "name": ref,
                    "manifest": {
                        "mediaType": "application/vnd.oci.image.index.v1+json",
                        "digest": digest,
                        "size": 2048,
                        "manifests": [
                            {
                                "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                "digest": "sha256:attestation",
                                "size": 512,
                                "platform": {"architecture": "unknown", "os": "unknown"},
                                "annotations": {
                                    "vnd.docker.reference.type": "attestation-manifest",
                                    "vnd.docker.reference.digest": "sha256:amd64",
                                },
                            },
                            {
                                "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                "digest": "sha256:amd64",
                                "size": 1536,
                                "platform": {"architecture": "amd64", "os": "linux"},
                            },
                        ],
                    },
                    "image": {"config": {"Labels": {"mars.build.inputs": label}}},
                }

            return json.dumps(payload, ensure_ascii=False)


        def docker_inspect(state, args):
            rest = args[3:]
            ref = None
            fmt = None
            index = 0

            while index < len(rest):
                item = rest[index]
                if item == "--format":
                    if index + 1 >= len(rest):
                        return 2, "", "missing --format value"
                    fmt = rest[index + 1]
                    index += 2
                elif item.startswith("--format="):
                    fmt = item.split("=", 1)[1]
                    index += 1
                else:
                    if ref is None:
                        ref = item
                    index += 1

            if ref is None:
                return 2, "", "missing image ref"

            entry = state.get("remote", {}).get(ref)

            # Старый buildx игнорирует такой шаблон и печатает текст, не JSON.
            if fmt == "{{.Manifest.Digest}}":
                digest = entry.get("digest", "") if entry else ""
                return (
                    0,
                    f"Name:      {ref}\n"
                    "MediaType: application/vnd.oci.image.index.v1+json\n"
                    f"Digest:    {digest}\n",
                    "",
                )

            if fmt != "{{json .}}":
                return 2, "", f"unsupported format {fmt}"
            if entry is None:
                return 1, "", f"ERROR: {ref}: not found"
            return 0, remote_json(entry, ref), ""


        def docker_create(state, state_path, args):
            rest = args[3:]
            tags = []
            source = None
            index = 0

            while index < len(rest):
                item = rest[index]
                if item == "--tag":
                    if index + 1 >= len(rest):
                        return 2, "", "missing --tag value"
                    tags.append(rest[index + 1])
                    index += 2
                elif item.startswith("--tag="):
                    tags.append(item.split("=", 1)[1])
                    index += 1
                elif item.startswith("-"):
                    index += 1
                else:
                    source = item
                    index += 1

            config = state.get("remote_create", {})
            if config.get("fail_before_mutate"):
                return 1, "", "ERROR: fake registry rejected create"

            source_digest = source.rsplit("@", 1)[1] if source and "@" in source else ""
            label = ""
            for entry in state.get("remote", {}).values():
                if entry.get("digest") == source_digest:
                    label = entry.get("label", "")
                    break

            mutate = config.get("mutate_digest") or source_digest
            fail_tag = config.get("fail_after_tag")
            fail_after_first = config.get("fail_after_first", False)
            remote = state.setdefault("remote", {})

            for position, tag in enumerate(tags):
                remote[tag] = {"label": label, "digest": mutate, "style": "index"}
                if fail_tag == tag or (fail_after_first and position == 0):
                    save_state(state_path, state)
                    return 1, "", f"ERROR: fake registry failed after {tag}"

            save_state(state_path, state)
            if config.get("exit", 0) != 0:
                return config["exit"], "", "ERROR: fake registry create failed"
            return 0, "", ""


        def docker_image_inspect(state, args):
            refs = [item for item in args[2:] if not item.startswith("-")]
            if not refs:
                return 2, "", "missing image ref"
            ref = refs[0]
            entry = state.get("local", {}).get(ref)
            if entry is None:
                return 1, "", f"Error: No such image: {ref}"
            payload = [
                {
                    "Id": entry.get("id", ""),
                    "Config": {"Labels": {"mars.build.inputs": entry.get("label", "")}},
                }
            ]
            return 0, json.dumps(payload), ""


        def docker_tag(state, state_path, args):
            source, target = args[1], args[2]
            config = state.get("local_tag", {})
            local = state.setdefault("local", {})
            fail_tag = config.get("fail_on_target")

            if fail_tag == target:
                if config.get("mutate_before_fail"):
                    source_entry = local.get(source)
                    if source_entry is not None:
                        local[target] = {
                            "id": config.get("mutate_id") or source_entry.get("id", ""),
                            "label": source_entry.get("label", ""),
                        }
                save_state(state_path, state)
                return 1, "", f"Error response from daemon: fake tag failed for {target}"

            source_entry = local.get(source)
            if source_entry is None:
                return 1, "", f"Error response from daemon: No such image: {source}"

            local[target] = {
                "id": config.get("mutate_id") or source_entry.get("id", ""),
                "label": source_entry.get("label", ""),
            }
            save_state(state_path, state)
            if config.get("exit", 0) != 0:
                return config["exit"], "", "Error response from daemon: fake tag failed"
            return 0, "", ""


        def handle_docker(state, state_path, args):
            if args[:3] == ["buildx", "imagetools", "inspect"]:
                return docker_inspect(state, args)
            if args[:3] == ["buildx", "imagetools", "create"]:
                return docker_create(state, state_path, args)
            if args[:2] == ["image", "inspect"]:
                return docker_image_inspect(state, args)
            if args[:1] == ["tag"] and len(args) == 3:
                return docker_tag(state, state_path, args)
            return 1, "", f"fake docker: unsupported args {args}"


        def handle_git(state, args):
            git = state.get("git", {})
            if (
                args[:1] == ["rev-parse"]
                and len(args) >= 4
                and args[1:3] == ["--verify", "--quiet"]
            ):
                ref = args[3]
                tag = ref[len("refs/tags/"):] if ref.startswith("refs/tags/") else ref
                if tag in git.get("tags", []):
                    return 0, "0123456789abcdef\n", ""
                return 1, "", ""

            if args[:1] == ["describe"]:
                # cmd.exe в .cmd-обёртке съедает ^, поэтому смотрим и без него.
                target = args[-1].rstrip("^")
                value = git.get("describe", {}).get(target)
                if value:
                    return 0, value + "\n", ""
                return 128, "", f"fatal: No names found for {target}"

            return 1, "", f"fake git: unsupported args {args}"


        def main():
            tool = sys.argv[1]
            args = sys.argv[2:]
            state_path = os.environ["MARS_FAKE_TOOL_STATE"]
            log_call(os.environ.get("MARS_FAKE_TOOL_LOG", ""), tool, args)
            state = load_state(state_path)

            if tool == "docker":
                code, out, err = handle_docker(state, state_path, args)
            elif tool == "git":
                code, out, err = handle_git(state, args)
            else:
                code, out, err = 2, "", f"unknown tool {tool}"

            if out:
                sys.stdout.write(out)
            if err:
                sys.stderr.write(err)
            return code


        if __name__ == "__main__":
            sys.exit(main())
        """;
}
