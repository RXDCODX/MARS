using System.Text.RegularExpressions;

namespace MARS.Gateway.Tests;

/// <summary>
/// Dev-оверрайд <c>docker-compose.dev.yml</c>: сервисы запускают готовый
/// publish-артефакт, а не собирают исходники внутри контейнера.
/// </summary>
/// <remarks>
/// Стадия <c>dev</c> из Dockerfile удалена, backend-образы собираются стадией
/// <c>final</c>: <c>dotnet publish</c> выполняется во время
/// <c>docker compose build</c>, а контейнер только исполняет ENTRYPOINT образа.
/// Поэтому исходники в контейнер не монтируются, SDK внутри нет, и набор томов
/// <c>obj</c>/<c>bin</c> больше не нужен: гонок за общие артефакты быть не может.
/// </remarks>
public partial class DevComposeTests
{
    /// <summary>
    /// Dev-сервисы не переопределяют <c>command</c>: запуск идёт из ENTRYPOINT.
    /// </summary>
    /// <remarks>
    /// Любая своя команда означает <c>dotnet run</c>/<c>build</c>/<c>watch</c>
    /// внутри контейнера — то есть возврат компиляции на старте, SDK-образа и
    /// расхождения с прод-артефактом.
    /// </remarks>
    [Fact]
    public void DevСервисыЗапускаютсяИзEntrypointОбраза()
    {
        var services = AppServices();

        Assert.True(services.Count > 0, "В docker-compose.dev.yml не нашлось ни одного сервиса.");

        var offenders = services
            .Where(service => CommandKey().IsMatch(service.Block))
            .Select(service => service.Name)
            .ToList();

        Assert.True(
            offenders.Count == 0,
            "Dev-сервисы не должны задавать command — запуск берётся из ENTRYPOINT образа: "
                + string.Join(", ", offenders)
        );
    }

    /// <summary>
    /// Исходники репозитория в контейнеры не монтируются.
    /// </summary>
    /// <remarks>
    /// Bind-mount репозитория (<c>./:/src</c>) осмыслен только вместе с SDK и
    /// сборкой на старте. В prebuilt-режиме он даёт единственный эффект: правки
    /// кода незаметно расходятся с тем, что исполняет контейнер.
    /// </remarks>
    [Fact]
    public void DevСервисыНеМонтируютИсходники()
    {
        var services = AppServices();

        Assert.True(services.Count > 0, "В docker-compose.dev.yml не нашлось ни одного сервиса.");

        foreach (var (name, block) in services)
        {
            var underSrc = Mounts(block)
                .Where(target => target.StartsWith("/src", StringComparison.Ordinal))
                .ToList();

            Assert.True(
                underSrc.Count == 0,
                $"Сервис {name} монтирует каталог исходников: " + string.Join(", ", underSrc)
            );
        }
    }

    /// <summary>
    /// Все именованные тома dev-сервисов объявлены в корневой секции volumes.
    /// </summary>
    [Fact]
    public void DevСервисыИспользуютТолькоОбъявленныеИменованныеТома()
    {
        var declared = DeclaredVolumes();
        var missing = AppServices()
            .SelectMany(service =>
                NamedVolumes(service.Block)
                    .Where(volume => !declared.Contains(volume))
                    .Select(volume => $"{service.Name}: {volume}")
            )
            .ToList();

        Assert.True(
            missing.Count == 0,
            "В docker-compose.dev.yml используются необъявленные именованные тома:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, missing)
        );
    }

    [Fact]
    public void ClientUiDevInheritsStaticNginxImage()
    {
        var devText = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.dev.yml")
        );

        Assert.DoesNotContain(
            "client-ui",
            AllServices().Select(entry => entry.Name),
            StringComparer.Ordinal
        );
        Assert.DoesNotContain("dev-client-ui-node-modules", devText, StringComparison.Ordinal);
        Assert.DoesNotContain("/ui/ClientApp", devText, StringComparison.Ordinal);
        Assert.DoesNotContain("VITE_HMR_CLIENT_PORT", devText, StringComparison.Ordinal);
        Assert.DoesNotContain("yarn dev", devText, StringComparison.Ordinal);

        var baseBlock = ComposeFile.Block("client-ui");

        Assert.Contains(
            "dockerfile: src/MARS.ClientUi/Dockerfile",
            baseBlock,
            StringComparison.Ordinal
        );
        // nginx-unprivileged слушает 8080 и работает не под root.
        Assert.Contains("expose: [\"8080\"]", baseBlock, StringComparison.Ordinal);
        Assert.Contains("healthz", baseBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("volumes:", baseBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("depends_on:", baseBlock, StringComparison.Ordinal);
    }

    /// <summary>
    /// Блоки-публикации задают только порты и ничего больше.
    /// </summary>
    private static readonly HashSet<string> DevSpecificBlocks = ["prometheus"];

    [Fact]
    public void ПубликующиеБлокиЗадаютТолькоПорты()
    {
        var publishing = AllServices()
            .Where(entry => !entry.Block.Contains("*dev-defaults", StringComparison.Ordinal))
            .ToList();

        Assert.True(
            publishing.Count > 0,
            "В docker-compose.dev.yml нет ни одного блока с публикацией портов."
        );

        foreach (var (name, block) in publishing)
        {
            if (DevSpecificBlocks.Contains(name))
            {
                continue;
            }

            var keys = block
                .Split('\n')
                .Skip(1)
                .Select(line => line.Trim())
                .Where(line =>
                    line.Length > 0
                    && line[0] != '#'
                    && !line.StartsWith("- ", StringComparison.Ordinal)
                )
                .ToList();

            Assert.True(
                keys.Count == 1 && keys[0] == "ports:",
                $"Блок сервиса {name} в dev-оверрайде задаёт не только публикацию портов:"
                    + Environment.NewLine
                    + block
            );
        }
    }

    /// <summary>
    /// Сервисы, которые dev-оверрайд собирает и запускает в контейнерах.
    /// </summary>
    private static List<(string Name, string Block)> AppServices() =>
        [
            .. AllServices()
                .Where(entry => entry.Block.Contains("*dev-defaults", StringComparison.Ordinal)),
        ];

    /// <summary>Сервисы оверрайда вместе с текстом их блоков.</summary>
    private static List<(string Name, string Block)> AllServices()
    {
        var path = ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.dev.yml");
        var lines = File.ReadAllLines(path);
        var section = Array.FindIndex(lines, line => line == "services:");

        Assert.True(section >= 0, "В docker-compose.dev.yml нет секции services.");

        var starts = new List<(int Line, string Name)>();
        var end = lines.Length;

        for (var index = section + 1; index < lines.Length; index++)
        {
            if (IsSectionEnd(lines[index]))
            {
                end = index;
                break;
            }

            var match = ServiceStart().Match(lines[index]);
            if (match.Success)
            {
                starts.Add((index, match.Groups["name"].Value));
            }
        }

        var services = new List<(string, string)>();

        for (var service = 0; service < starts.Count; service++)
        {
            var next = service + 1 < starts.Count ? starts[service + 1].Line : end;

            services.Add(
                (starts[service].Name, string.Join('\n', lines[starts[service].Line..next]))
            );
        }

        return services;
    }

    /// <summary>Точки монтирования блока: список из ключа <c>volumes</c>.</summary>
    private static List<string> Mounts(string block)
    {
        var lines = block.Split('\n');
        var start = Array.FindIndex(lines, line => VolumesKey().IsMatch(line));

        if (start < 0)
        {
            return [];
        }

        var mounts = new List<string>();

        for (var index = start + 1; index < lines.Length; index++)
        {
            var match = Mount().Match(lines[index]);

            if (match.Success)
            {
                mounts.Add(match.Groups["target"].Value);
            }
            else if (!string.IsNullOrWhiteSpace(lines[index]) && !IsListItem(lines[index]))
            {
                break;
            }
        }

        return mounts;
    }

    /// <summary>Именованные тома, используемые сервисом в его секции volumes.</summary>
    private static List<string> NamedVolumes(string block)
    {
        var lines = block.Split('\n');
        var start = Array.FindIndex(lines, line => VolumesKey().IsMatch(line));

        if (start < 0)
        {
            return [];
        }

        var names = new List<string>();

        for (var index = start + 1; index < lines.Length; index++)
        {
            var line = lines[index].Trim();

            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (!line.StartsWith("-", StringComparison.Ordinal))
            {
                break;
            }

            var mapping = line[1..].Trim();
            var separator = mapping.IndexOf(':');

            if (separator < 0)
            {
                continue;
            }

            var source = mapping[..separator].Trim().Trim('"', '\'');
            if (
                string.IsNullOrWhiteSpace(source)
                || source.StartsWith(".", StringComparison.Ordinal)
                || source.StartsWith("/", StringComparison.Ordinal)
                || source.StartsWith("${", StringComparison.Ordinal)
            )
            {
                continue;
            }

            names.Add(source);
        }

        return names;
    }

    /// <summary>Имена томов, объявленных в корневой секции volumes.</summary>
    private static HashSet<string> DeclaredVolumes()
    {
        var path = ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.dev.yml");
        var lines = File.ReadAllLines(path);
        var section = Array.FindIndex(lines, line => line == "volumes:");

        Assert.True(section >= 0, "В docker-compose.dev.yml нет корневой секции volumes.");

        var declared = new HashSet<string>(StringComparer.Ordinal);

        for (var index = section + 1; index < lines.Length; index++)
        {
            var match = DeclaredVolume().Match(lines[index]);

            if (match.Success)
            {
                declared.Add(match.Groups["name"].Value);
            }
            else if (
                !string.IsNullOrWhiteSpace(lines[index])
                && !lines[index].StartsWith(' ')
                && !lines[index].TrimStart().StartsWith('#')
            )
            {
                break;
            }
        }

        return declared;
    }

    /// <summary>Строка заканчивает секцию <c>services</c> верхнего уровня.</summary>
    private static bool IsSectionEnd(string line) =>
        !string.IsNullOrWhiteSpace(line) && !line.StartsWith(' ') && line.TrimStart()[0] != '#';

    private static bool IsListItem(string line) => line.TrimStart().StartsWith('-');

    [GeneratedRegex("^  (?<name>[A-Za-z0-9_.-]+):\\s*$")]
    private static partial Regex ServiceStart();

    [GeneratedRegex("^\\s*command:\\s*(?<value>\\[.+\\])\\s*$", RegexOptions.Multiline)]
    private static partial Regex CommandKey();

    [GeneratedRegex("^\\s*volumes:\\s*$")]
    private static partial Regex VolumesKey();

    [GeneratedRegex("^  (?<name>[A-Za-z0-9_.-]+):\\s*$")]
    private static partial Regex DeclaredVolume();

    /// <summary>Элемент списка томов: путь внутри контейнера, то есть часть после двоеточия.</summary>
    [GeneratedRegex("^\\s*-\\s*\\S+:(?<target>/\\S+)\\s*$")]
    private static partial Regex Mount();
}
