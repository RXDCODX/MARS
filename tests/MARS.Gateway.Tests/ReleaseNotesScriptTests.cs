using System.Diagnostics;
using Xunit;

namespace MARS.Gateway.Tests;

/// <summary>
/// Генератор заметок релиза: группировка conventional-коммитов между тегами.
/// </summary>
public class ReleaseNotesScriptTests
{
    [Fact]
    public void ГруппируетКоммитыПоТипамИСкрываетПустыеСекции()
    {
        var python = FindPython();

        if (python is null)
        {
            Assert.Skip("Ни python, ни python3 не найдены — скрипт заметок не проверяется.");
            return;
        }

        var root = Directory.CreateTempSubdirectory("mars-release-notes-");

        try
        {
            RunGit(root.FullName, "init", "-q");
            RunGit(root.FullName, "config", "user.email", "test@example.com");
            RunGit(root.FullName, "config", "user.name", "Test");

            var old = Commit(root.FullName, "feat(old): вне релиза");
            RunGit(root.FullName, "tag", "v1.0.0");

            var feat = Commit(root.FullName, "feat(player): добавить seek");
            var fix = Commit(root.FullName, "fix(ci): починить сборку");
            var chore = Commit(root.FullName, "chore: обновить зависимости");
            var docs = Commit(root.FullName, "docs: описать релиз");
            var test = Commit(root.FullName, "test(api): покрыть парсер");
            var other = Commit(root.FullName, "нестандартный коммит");
            var breaking = Commit(root.FullName, "fix!: ломающее исправление");
            RunGit(root.FullName, "tag", "v1.1.0");

            var script = ClientUiImageWorkflowTests.FindRepositoryFile(
                ".github",
                "scripts",
                "release-notes.py"
            );
            var result = RunPython(python, root.FullName, script, "v1.1.0");

            Assert.Equal(0, result.ExitCode);
            Assert.Equal("", result.StandardError);
            Assert.Equal(
                Expected(feat, fix, chore, docs, test, other, breaking)
                    .Replace("\r\n", "\n", StringComparison.Ordinal),
                result.StandardOutput.Replace("\r\n", "\n", StringComparison.Ordinal)
            );
            Assert.DoesNotContain(old, result.StandardOutput, StringComparison.Ordinal);
        }
        finally
        {
            // Объекты git на Windows помечены read-only и иначе не удаляются.
            foreach (
                var file in Directory.EnumerateFiles(
                    root.FullName,
                    "*",
                    SearchOption.AllDirectories
                )
            )
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            root.Delete(recursive: true);
        }
    }

    private static string Expected(
        string feat,
        string fix,
        string chore,
        string docs,
        string test,
        string other,
        string breaking
    ) =>
        $"""
            ## Новые возможности

            - **player:** добавить seek ([{feat[..7]}](https://github.com/owner/repo/commit/{feat}))

            ## Исправления

            - ломающее исправление ([{breaking[
                ..7
            ]}](https://github.com/owner/repo/commit/{breaking}))
            - **ci:** починить сборку ([{fix[..7]}](https://github.com/owner/repo/commit/{fix}))

            ## Документация

            - описать релиз ([{docs[..7]}](https://github.com/owner/repo/commit/{docs}))

            ## Тесты

            - **api:** покрыть парсер ([{test[..7]}](https://github.com/owner/repo/commit/{test}))

            ## Обслуживание

            - обновить зависимости ([{chore[..7]}](https://github.com/owner/repo/commit/{chore}))

            ## Прочее

            - нестандартный коммит ([{other[..7]}](https://github.com/owner/repo/commit/{other}))

            """;

    private static string Commit(string root, string message)
    {
        RunGit(root, "commit", "--allow-empty", "-q", "-m", message);
        return RunGit(root, "rev-parse", "HEAD").Trim();
    }

    private static string RunGit(string root, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process =
            Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить git.");

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        Assert.True(process.ExitCode == 0, $"git {string.Join(' ', arguments)}: {error}");
        return output;
    }

    private static ProcessResult RunPython(
        PythonInterpreter python,
        string root,
        string script,
        string tag
    )
    {
        var startInfo = new ProcessStartInfo(python.Executable)
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in python.Prefix)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.ArgumentList.Add(script);
        startInfo.ArgumentList.Add(tag);
        startInfo.Environment["GITHUB_REPOSITORY"] = "owner/repo";
        startInfo.Environment["GITHUB_SERVER_URL"] = "https://github.com";

        using var process =
            Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Не удалось запустить {python.Executable}.");

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        return new ProcessResult(process.ExitCode, output, error);
    }

    private static PythonInterpreter? FindPython()
    {
        foreach (
            var candidate in new[]
            {
                new PythonInterpreter("python", Array.Empty<string>()),
                new PythonInterpreter("python3", Array.Empty<string>()),
                new PythonInterpreter("py", ["-3"]),
            }
        )
        {
            try
            {
                var startInfo = new ProcessStartInfo(candidate.Executable)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                foreach (var argument in candidate.Prefix)
                {
                    startInfo.ArgumentList.Add(argument);
                }

                startInfo.ArgumentList.Add("--version");

                using var process = Process.Start(startInfo);

                if (process is null)
                {
                    continue;
                }

                process.WaitForExit();

                if (process.ExitCode == 0)
                {
                    return candidate;
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Кандидат не установлен — пробуем следующий.
            }
        }

        return null;
    }

    private sealed record PythonInterpreter(string Executable, string[] Prefix);

    private sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
}
