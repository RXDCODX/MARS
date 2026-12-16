using System.Text.RegularExpressions;

namespace MARS.Gateway.Tests;

/// <summary>
/// Проверки разбиения навигационных тестов на shard'ы и запуска в e2e-контейнере.
/// </summary>
public sealed partial class E2eWorkflowTests
{
    /// <summary>
    /// Каждый класс из общей коллекции обязан попасть ровно в один shard: иначе
    /// новый тест молча не запустится в CI, потому что контейнеры фильтруют по trait.
    /// </summary>
    [Fact]
    public void Каждый_класс_навигационных_тестов_отнесён_к_одному_shard()
    {
        var collectionFile = ClientUiImageWorkflowTests.FindRepositoryFile(
            "tests",
            "MARS.ClientUi.Tests",
            "ClientUiCollection.cs"
        );
        var directory = Path.GetDirectoryName(collectionFile)!;
        var classes = 0;
        var shards = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in Directory.GetFiles(directory, "*.cs"))
        {
            var text = File.ReadAllText(file);

            if (!text.Contains("[Collection(ClientUiCollection.Name)]", StringComparison.Ordinal))
            {
                continue;
            }

            classes++;
            var matches = ShardTrait().Matches(text);

            Assert.True(
                matches.Count > 0,
                $"{Path.GetFileName(file)} входит в ClientUiCollection, но не имеет [Trait(\"Shard\", \"A\"|\"B\"|\"C\")]. "
                    + "Такой класс не попадёт ни в один shard e2e."
            );
            for (var index = 0; index < matches.Count; index++)
            {
                shards.Add(matches[index].Groups["shard"].Value);
            }
        }

        Assert.True(classes > 0, "Не найдено ни одного класса навигационных тестов.");
        Assert.Equal(
            new[] { "A", "B", "C" },
            shards.OrderBy(shard => shard, StringComparer.Ordinal)
        );
    }

    /// <summary>
    /// Образ тестов запускает xUnit-раннер напрямую, а не через MTP, поэтому
    /// фильтры и TRX должны быть в его синтаксисе.
    /// </summary>
    [Fact]
    public void Запуск_шардов_использует_флаги_xunit_и_пишет_trx()
    {
        var script = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(".github", "scripts", "e2e-tests.sh")
        );

        Assert.Contains("-trait \"Shard=A\"", script, StringComparison.Ordinal);
        Assert.Contains("-trait \"Shard=B\"", script, StringComparison.Ordinal);
        Assert.Contains("-trait \"Shard=C\"", script, StringComparison.Ordinal);
        Assert.Contains("-result-trx", script, StringComparison.Ordinal);
        Assert.DoesNotContain("--filter-trait", script, StringComparison.Ordinal);
        Assert.DoesNotContain("--report-trx", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// Новый сервис в docker-compose.yml без строки в e2e-build.sh останется без
    /// тонкого образа, и compose up --no-build упадёт уже на стенде.
    /// </summary>
    [Fact]
    public void Сборка_e2e_знает_все_сервисы_compose()
    {
        var compose = File.ReadAllLines(
            ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.yml")
        );
        var script = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(".github", "scripts", "e2e-build.sh")
        );
        var services = new HashSet<string>(StringComparer.Ordinal);
        string? current = null;

        foreach (var line in compose)
        {
            var serviceMatch = ServiceHeader().Match(line);
            if (serviceMatch.Success)
            {
                current = serviceMatch.Groups["service"].Value;
                continue;
            }

            if (
                current is not null
                && line.TrimStart().StartsWith("dockerfile:", StringComparison.Ordinal)
            )
            {
                services.Add(current);
            }
        }

        services.Remove("client-ui");

        Assert.NotEmpty(services);
        foreach (var service in services)
        {
            Assert.Contains($"{service}|", script, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(
            script.Split('\n'),
            line =>
                line.Contains("docker compose", StringComparison.Ordinal)
                && line.Contains(" build", StringComparison.Ordinal)
        );
    }

    [GeneratedRegex(@"\[Trait\(""Shard"", ""(?<shard>[ABC])""\)\]")]
    private static partial Regex ShardTrait();

    [GeneratedRegex(@"^  (?<service>[a-z0-9-]+):$")]
    private static partial Regex ServiceHeader();
}
