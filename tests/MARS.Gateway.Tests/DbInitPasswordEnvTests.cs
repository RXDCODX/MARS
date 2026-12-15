using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MARS.Gateway.Tests;

/// <summary>
/// Пароли ролей из <c>01-databases.sh</c> доходят до контейнера postgres и до
/// окружения e2e-стенда.
/// </summary>
/// <remarks>
/// <para>
/// <c>db-init</c> проверяет все пароли до любых изменений и при пустой
/// переменной выходит, не создав ни одной базы: сервисы получают
/// <c>password authentication failed</c>, а postgres остаётся нездоровым. Роль
/// попадает в контейнер только через <c>environment</c> сервиса <c>postgres</c>:
/// забытая там переменная превращается в пустоту, даже если она есть в шаблонах,
/// compose-сервисах и job'е CI. Так уже было с Shikimori, затем со Steam.
/// </para>
/// <para>
/// Поэтому список переменных берётся из самого скрипта, а не пишется в тесте:
/// новая роль без записи в compose или CI попадёт сюда сама.
/// </para>
/// </remarks>
public sealed partial class DbInitPasswordEnvTests
{
    private const string ScriptPath = "infrastructure/db-init/01-databases.sh";

    [Fact]
    public void ВсеПаролиРолейПереданыВКонтейнерPostgres()
    {
        var required = RolePasswords();
        var provided = EnvironmentKeys(ComposeFile.Block("postgres"));

        AssertContainsAll(required, provided, "docker-compose.yml: сервис postgres");
    }

    [Fact]
    public void ВсеПаролиРолейПереданыВСервисDbInit()
    {
        var required = RolePasswords();
        var block = ComposeFile.Block("db-init");
        var provided = EnvironmentKeys(block);

        AssertContainsAll(required, provided, "docker-compose.yml: сервис db-init");
        // Подключение идёт через loopback в namespace postgres (pg_hba trust):
        // пароль суперпользователя в существующем томе мог разойтись с env.
        Assert.Contains("network_mode: \"service:postgres\"", block, StringComparison.Ordinal);
        Assert.Contains("PGHOST: 127.0.0.1", block, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData(".github/workflows/e2e-only.yml")]
    public void ПаролиРолейЗаданыВОкруженииJobE2e(string workflowFile)
    {
        var required = RolePasswords();
        var workflow = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(workflowFile.Split('/'))
        );
        var provided = EnvironmentKeys(JobBlock(workflow, "e2e"));

        AssertContainsAll(required, provided, $"{workflowFile}: job e2e");
    }

    private static void AssertContainsAll(
        List<(string Database, string Role, string Variable)> required,
        HashSet<string> provided,
        string source
    )
    {
        var missing = required
            .Where(entry => !provided.Contains(entry.Variable))
            .Select(entry => $"  {entry.Variable} ({entry.Database})")
            .ToList();

        Assert.True(
            missing.Count == 0,
            source
                + " не задаёт пароли ролей из "
                + ScriptPath
                + ":"
                + Environment.NewLine
                + string.Join(Environment.NewLine, missing)
                + Environment.NewLine
                + "Без них db-init выходит на проверке паролей, не создав ни одной базы."
        );
    }

    private static List<(string Database, string Role, string Variable)> RolePasswords()
    {
        var script = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(ScriptPath.Split('/'))
        );
        var entries = DatabaseEntry()
            .Matches(script)
            .Select(match =>
                (
                    Database: match.Groups["database"].Value,
                    Role: match.Groups["role"].Value,
                    Variable: match.Groups["variable"].Value
                )
            )
            .ToList();

        Assert.True(entries.Count > 0, $"{ScriptPath}: не найдено ни одной строки базы.");

        return entries;
    }

    /// <summary>
    /// Ключи с непустым значением из блока <c>environment</c> (compose) или
    /// <c>env</c> (job workflow).
    /// </summary>
    private static HashSet<string> EnvironmentKeys(string yaml)
    {
        var lines = yaml.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        var start = Array.FindIndex(lines, line => EnvironmentHeader().IsMatch(line));

        Assert.True(start >= 0, "В блоке не найден environment (env) с ключами окружения.");

        var keys = new HashSet<string>(StringComparer.Ordinal);

        for (var index = start + 1; index < lines.Length; index++)
        {
            var line = lines[index];
            var trimmed = line.Trim();

            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            var indent = line.Length - line.TrimStart(' ').Length;

            if (indent <= 4)
            {
                break;
            }

            var match = EnvironmentEntry().Match(line);

            if (match.Success)
            {
                keys.Add(match.Groups["key"].Value);
            }
        }

        return keys;
    }

    private static string JobBlock(string workflow, string job)
    {
        var lines = workflow.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        var start = Array.FindIndex(lines, line => line == $"  {job}:");

        Assert.True(start >= 0, $"В workflow нет job'а {job}.");

        var end = lines.Length;

        for (var index = start + 1; index < lines.Length; index++)
        {
            var line = lines[index];

            if (
                (line.Length > 0 && !line.StartsWith(' ') && !line.StartsWith('#'))
                || NextJob().IsMatch(line)
            )
            {
                end = index;
                break;
            }
        }

        return string.Join('\n', lines[start..end]);
    }

    [GeneratedRegex(
        @"^\s*""(?<database>[a-z0-9_]+)\|(?<role>[a-z0-9_]+)\|(?<variable>MARS_[A-Z0-9_]+)""\s*$",
        RegexOptions.Multiline
    )]
    private static partial Regex DatabaseEntry();

    [GeneratedRegex(@"^    (?:environment|env):\s*$")]
    private static partial Regex EnvironmentHeader();

    [GeneratedRegex(@"^      (?<key>[A-Za-z0-9_]+):[ \t]+\S")]
    private static partial Regex EnvironmentEntry();

    [GeneratedRegex(@"^  [A-Za-z0-9_-]+:\s*$")]
    private static partial Regex NextJob();
}
