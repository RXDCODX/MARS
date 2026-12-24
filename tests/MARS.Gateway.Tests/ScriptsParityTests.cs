using System.Text.RegularExpressions;
using MARS.Platform.Infrastructure.Development;

namespace MARS.Gateway.Tests;

/// <summary>
/// Договорённости скриптов <c>scripts/windows</c> и <c>scripts/unix</c>.
/// </summary>
/// <remarks>
/// <para>
/// Скрипты на двух платформах — это два релиза одного набора, и именно поэтому
/// они расходятся тихо: описал <c>release.sh</c>, на Windows остался старый
/// <c>release.ps1</c>, и никто этого не заметил, потому что обе стороны
/// продолжают работать. CI тоже ничего не скажет: скрипты не входят ни в сборку,
/// ни в тестовую матрицу.
/// </para>
/// <para>Что проверяется и почему:</para>
/// <list type="bullet">
/// <item>
/// один набор действий на обеих платформах: разные действия на двух платформах
/// расходятся тихо;
/// </item>
/// <item>
/// корень репозитория ищется от каталога скрипта, а абсолютных путей машины нет:
/// скрипт, зашитый на <c>D:\VS\MARS</c>, работает у одного человека;
/// </item>
/// <item>
/// фильтры тестов остаются в синтаксисе Microsoft.Testing.Platform: фильтр
/// VSTest-вида находит ноль тестов и выходит с кодом 8, то есть выглядит как
/// «тестов нет», а не как ошибка;
/// </item>
/// <item>
/// фильтры покрытия в unix-скрипте совпадают с каноническими из
/// <c>.github/scripts/coverage-local.ps1</c>: локальное число покрытия должно
/// оставаться тем же, что в CI, а это тихо перестаёт выполняться при смене
/// одного фильтра;
/// </item>
/// <item>
/// списки образов и тестовых проектов читаются из репозитория, а не зашиты:
/// зашитый список однажды опубликовал бы лишний образ или промолчал бы про
/// забытый — ровно то, что уже было со сводкой релиза, где <c>client-ui</c> и
/// <c>shikimori</c> публиковались, но в итог не попадали;
/// </item>
/// <item>
/// merge и безусловный push не выполняются: скрипт не имеет права сливать ветку
/// или публиковать образы без явного указания;
/// </item>
/// <item>
/// диалог предлагается только в терминале: в CI и в конвейере stdin — не
/// терминал, и ожидание клавиши выглядело бы как зависший скрипт. Общий помощник
/// и его неинтерактивный режим обязаны быть на обеих платформах. Наличие
/// помощника и вызовов в скриптах стерегут проверки исходников ниже, а сам
/// контракт исполняется в тестах <c>Самопроверка_помощника_диалога_проходит</c>,
/// <c>Самопроверка_env_sync_проходит</c> и <c>Выбор_*</c>.
/// </item>
/// </list>
/// <para>
/// Файлы читаются через <see cref="ClientUiImageWorkflowTests.FindRepositoryFile"/>:
/// копировать <c>scripts/**</c> в выход теста не нужно, а путь вглубь от
/// <c>bin/Release</c> рассыпался бы при смене конфигурации сборки.
/// </para>
/// </remarks>
public partial class ScriptsParityTests
{
    [Fact]
    public void StackUpУдаляетOrphansНаОбеихПлатформах()
    {
        var windows = Read("windows", "stack");
        var unix = Read("unix", "stack");
        var windowsUp = "@(\"up\", \"-d\", \"--remove-orphans\")";
        var unixUp = "arguments=(up -d --remove-orphans)";

        Assert.Equal(2, Regex.Matches(windows, Regex.Escape(windowsUp)).Count);
        Assert.Equal(2, Regex.Matches(unix, Regex.Escape(unixUp)).Count);
    }

    /// <summary>
    /// Dry-run dev-стенда собирает образы поштучно отдельным шагом, и в наборе
    /// есть <c>client-ui</c>, а <c>up</c> больше не получает <c>--build</c>.
    /// </summary>
    /// <remarks>
    /// Текстовая проверка искала в исходниках <c>build client-ui</c> и не видела
    /// возврата к <c>up --build</c>: тогда все образы снова собирались бы одним
    /// bake, а он на этом стенде упирается в собственный дедлайн BuildKit.
    /// Поведенческая проверка запускает скрипт с <c>--dry-run</c> и смотрит на
    /// напечатанные команды. Явный список сервисов не требует ни Docker, ни
    /// <c>compose config</c>, ни файла окружения — поэтому тест работает и в CI,
    /// где <c>.env.development</c> нет и корень репозитория не мутируется.
    /// </remarks>
    [Fact]
    public void DevDryRunСобираетОбразыПоштучноИБезBuildУUp()
    {
        var checkedPlatforms = 0;

        var windows = RunPowerShell(
            ". ./scripts/windows/stack.ps1 -Action Up -Dev -DryRun -Service client-ui,gateway"
        );

        if (windows is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, windows.ExitCode);
            AssertDevBuildStep(windows.Output);
        }

        var unix = RunBash(
            "./scripts/unix/stack.sh --action up --dev --dry-run "
                + "--service client-ui --service gateway"
        );

        if (unix is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, unix.ExitCode);
            AssertDevBuildStep(unix.Output);
        }

        Assert.True(
            checkedPlatforms > 0,
            "Не найден ни PowerShell, ни bash: поштучная сборка dev-стенда не проверена."
        );
    }

    /// <summary>
    /// Принудительная сборка и хэш входов есть на обеих платформах; dry-run
    /// с force по-прежнему печатает поштучные build-команды.
    /// </summary>
    [Fact]
    public void StackForceBuildИХэшВходовНаОбеихПлатформах()
    {
        Assert.Contains("-ForceBuild", Read("windows", "stack"), StringComparison.Ordinal);
        Assert.Contains("--force-build", Read("unix", "stack"), StringComparison.Ordinal);

        foreach (var platform in Platforms)
        {
            var common = Read(platform, "common");
            var stack = Read(platform, "stack");
            Assert.Contains("docker_inputs.py", common, StringComparison.Ordinal);
            Assert.Contains("MARS_BUILD_INPUTS_HASH", common + stack, StringComparison.Ordinal);
            Assert.Contains("mars.build.inputs", common + stack, StringComparison.Ordinal);
        }

        var checkedPlatforms = 0;

        var windows = RunPowerShell(
            ". ./scripts/windows/stack.ps1 -Action Up -Dev -DryRun -ForceBuild "
                + "-Service client-ui,gateway"
        );

        if (windows is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, windows.ExitCode);
            AssertDevBuildStep(windows.Output);
        }

        var unix = RunBash(
            "./scripts/unix/stack.sh --action up --dev --dry-run --force-build "
                + "--service client-ui --service gateway"
        );

        if (unix is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, unix.ExitCode);
            AssertDevBuildStep(unix.Output);
        }

        Assert.True(
            checkedPlatforms > 0,
            "Не найден ни PowerShell, ни bash: dry-run с force-build не проверен."
        );
    }

    /// <summary>Каталоги скриптов: имя — платформа.</summary>
    private static readonly string[] Platforms = ["windows", "unix"];

    /// <summary>Расширение скрипта платформы.</summary>
    private static string ExtensionOf(string platform) => platform == "windows" ? ".ps1" : ".sh";

    /// <summary>Маркер, по которому скрипт узнаёт свой каталог.</summary>
    private static string SelfMarkerOf(string platform) =>
        platform == "windows" ? "$PSScriptRoot" : "BASH_SOURCE";

    /// <summary>Имя файла скрипта платформы по его имени без расширения.</summary>
    private static string FileNameOf(string platform, string name) => name + ExtensionOf(platform);

    /// <summary>Корень репозитория: каталог, где лежит MARS.slnx.</summary>
    private static string RepositoryRoot
    {
        get
        {
            var solution = ClientUiImageWorkflowTests.FindRepositoryFile("MARS.slnx");
            var directory = Path.GetDirectoryName(solution);

            Assert.False(
                string.IsNullOrEmpty(directory),
                $"Не удалось определить корень репозитория: {solution}"
            );

            return directory!;
        }
    }

    /// <summary>Каталог скриптов платформы: <c>scripts/windows</c>, <c>scripts/unix</c>.</summary>
    private static string ScriptsRoot(string platform) =>
        Path.Combine(RepositoryRoot, "scripts", platform);

    /// <summary>Имена скриптов платформы без расширения, по возрастанию.</summary>
    private static List<string> ScriptNames(string platform) =>
        Directory
            .EnumerateFiles(ScriptsRoot(platform))
            .Where(path =>
                string.Equals(
                    Path.GetExtension(path),
                    ExtensionOf(platform),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

    /// <summary>Текст скрипта.</summary>
    private static string Read(string platform, string name) =>
        File.ReadAllText(Path.Combine(ScriptsRoot(platform), FileNameOf(platform, name)));

    /// <summary>
    /// Все скрипты обеих платформ парами «платформа — имя», кроме общего кода
    /// платформы: <c>common</c> подключается, а не запускается.
    /// </summary>
    private static IEnumerable<(string Platform, string Name)> ActionScripts()
    {
        foreach (var platform in Platforms)
        {
            foreach (var name in ScriptNames(platform))
            {
                if (!string.Equals(name, "common", StringComparison.Ordinal))
                {
                    yield return (platform, name);
                }
            }
        }
    }

    [Fact]
    public void Набор_действий_совпадает_на_обеих_платформах()
    {
        var windows = ScriptNames("windows").Where(name => name != "common").ToList();
        var unix = ScriptNames("unix").Where(name => name != "common").ToList();

        Assert.NotEmpty(windows);
        Assert.Equal(windows, unix);
    }

    /// <summary>
    /// Локальный гейт запускает тот же Roslyn-анализатор на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Проверка сканирует все отслеживаемые C#-файлы, а не только закоммиченный diff:
    /// иначе локальный гейт пропустит незакоммиченные правки.
    /// </remarks>
    [Fact]
    public void Verify_останавливается_при_нарушении_правила_типов_и_ограничивает_список()
    {
        foreach (var platform in Platforms)
        {
            var text = Read(platform, "verify");
            Assert.Contains("SingleClassPerFile.csproj", text, StringComparison.Ordinal);

            if (platform == "windows")
            {
                // PowerShell uses argument splatting to preserve paths with spaces.
                Assert.Contains("$analyzerArguments = @(", text, StringComparison.Ordinal);
                Assert.Contains("\"run\",", text, StringComparison.Ordinal);
                Assert.Contains("& dotnet @analyzerArguments", text, StringComparison.Ordinal);
            }
            else
            {
                Assert.Contains("dotnet run", text, StringComparison.Ordinal);
            }

            Assert.Contains("--all", text, StringComparison.Ordinal);
            Assert.Contains("--max-files", text, StringComparison.Ordinal);
            Assert.Contains("Один верхнеуровневый тип на C# файл", text, StringComparison.Ordinal);

            var maxFilesOption =
                platform == "windows" ? "$MaxClassViolationFiles" : "--max-class-violation-files";
            Assert.Contains(maxFilesOption, text, StringComparison.Ordinal);

            var stopCommand =
                platform == "windows" ? "exit $classCheckExit" : "exit \"$class_check_exit\"";
            var buildCommand =
                platform == "windows" ? "$buildExit = Invoke-MarsGateStep" : "build_exit=0";
            var stopIndex = text.IndexOf(stopCommand, StringComparison.Ordinal);
            var buildIndex = text.IndexOf(buildCommand, StringComparison.Ordinal);

            Assert.True(
                stopIndex >= 0 && buildIndex > stopIndex,
                $"{FileNameOf(platform, "verify")} должен завершаться при нарушении правила типов "
                    + "до запуска сборки и тестов."
            );
        }
    }

    [Fact]
    public void Verify_останавливается_при_дубликатах_имён_моделей_и_контрактов()
    {
        foreach (var platform in Platforms)
        {
            var text = Read(platform, "verify");
            Assert.Contains("DuplicateTypeNames.csproj", text, StringComparison.Ordinal);
            Assert.Contains("--all", text, StringComparison.Ordinal);
            Assert.Contains("--max-files", text, StringComparison.Ordinal);

            var stopCommand =
                platform == "windows"
                    ? "exit $duplicateCheckExit"
                    : "exit \"$duplicate_check_exit\"";
            var buildCommand =
                platform == "windows" ? "$buildExit = Invoke-MarsGateStep" : "build_exit=0";
            var stopIndex = text.IndexOf(stopCommand, StringComparison.Ordinal);
            var buildIndex = text.IndexOf(buildCommand, StringComparison.Ordinal);

            Assert.True(
                stopIndex >= 0 && buildIndex > stopIndex,
                $"{FileNameOf(platform, "verify")} должен завершаться при нарушении дубликатов имён "
                    + "до запуска сборки и тестов."
            );
        }
    }

    [Fact]
    public void Auto_format_разделяет_типы_до_форматирования_и_коммита()
    {
        var workflow = File.ReadAllText(
            Path.Combine(RepositoryRoot, ".github", "workflows", "auto-format.yml")
        );

        var split = workflow.IndexOf("--all --fix", StringComparison.Ordinal);
        var format = workflow.IndexOf("dotnet csharpier format .", StringComparison.Ordinal);
        var commit = workflow.IndexOf("git commit -m", StringComparison.Ordinal);

        Assert.True(
            split >= 0 && format > split && commit > format,
            "auto-format должен разделять классы до CSharpier и коммитить результат в ветку chore/auto-format."
        );
    }

    [Fact]
    public void Storybook_pages_публикует_через_общий_скрипт()
    {
        var workflow = File.ReadAllText(
            Path.Combine(RepositoryRoot, ".github", "workflows", "storybook-pages.yml")
        );

        Assert.Contains(
            "scripts/unix/deploy-storybook-pages.sh",
            workflow,
            StringComparison.Ordinal
        );
        Assert.Contains("GITHUB_TOKEN", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("git init", workflow, StringComparison.Ordinal);
    }

    [Fact]
    public void У_обеих_платформ_есть_общий_код()
    {
        foreach (var platform in Platforms)
        {
            Assert.Contains("common", ScriptNames(platform));
        }
    }

    [Fact]
    public void Скрипт_ищет_корень_репозитория_от_себя()
    {
        foreach (var (platform, name) in ActionScripts())
        {
            var marker = SelfMarkerOf(platform);

            Assert.True(
                Read(platform, name).Contains(marker, StringComparison.Ordinal),
                $"{platform}/{FileNameOf(platform, name)} не ищет корень репозитория от каталога скрипта ({marker})."
                    + " Скрипт, зовущийся из Makefile или из IDE, работает иначе, чем вызванный из корня."
            );
        }
    }

    [Theory]
    [InlineData("D:\\")]
    [InlineData("C:\\Users")]
    [InlineData("/home/")]
    [InlineData("/Users/")]
    [InlineData("/mnt/c/")]
    public void В_скриптах_нет_путей_конкретной_машины(string machinePath)
    {
        foreach (var (platform, name) in ActionScripts())
        {
            Assert.False(
                Read(platform, name).Contains(machinePath, StringComparison.OrdinalIgnoreCase),
                $"{platform}/{FileNameOf(platform, name)} содержит путь машины: {machinePath}."
                    + " Скрипт с таким путём работает только у автора."
            );
        }
    }

    /// <summary>
    /// Скрипты, которые спрашивают пользователя, когда он за терминалом: у
    /// каждого есть пара на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Список не выводится из каталога намеренно: новый скрипт попадает сюда
    /// вместе с диалогом, а не становится «интерактивным» случайно. Тест ниже
    /// проверяет именно эту пару — платформу без помощника видно сразу.
    /// </remarks>
    private static readonly string[] InteractiveScripts =
    [
        "build",
        "test",
        "coverage",
        "migrate",
        "stack",
        "deploy",
        "network-attach",
        "ports",
        "release",
        "pr",
        "clean",
        "sweep",
        "frontend",
        "format",
        "generate-contracts",
        "local",
        "verify",
        "env-sync",
    ];

    /// <summary>
    /// Диалог рисует один <c>scripts/mars_prompt.py</c>, а обёртки платформ лишь
    /// зовут его и умеют выключить.
    /// </summary>
    /// <remarks>
    /// Две реализации меню разошлись бы молча, как разошлись бы две копии
    /// фильтров покрытия. Поэтому проверяется и общий помощник, и то, что
    /// <c>common.ps1</c>/<c>common.sh</c> зовут именно его: файл без вызова
    /// оставил бы на платформе самодельный <c>Read-Host</c>.
    /// <para>
    /// Это проверка исходников, а не поведения: она видит объявления и вызов,
    /// но не исполняет диалог. Контракт помощника исполняют
    /// <c>Самопроверка_помощника_диалога_проходит</c> и <c>Выбор_*</c>.
    /// </para>
    /// </remarks>
    [Fact]
    public void Помощник_интерактивного_ввода_есть_на_обеих_платформах()
    {
        var prompt = Path.Combine(RepositoryRoot, "scripts", "mars_prompt.py");

        Assert.True(
            File.Exists(prompt),
            "scripts/mars_prompt.py отсутствует: общей реализации диалога нет,"
                + " и каждая платформа рисует меню сама."
        );

        foreach (
            var name in new[]
            {
                "Test-MarsInteractive",
                "Read-MarsChoice",
                "Read-MarsText",
                "Read-MarsConfirm",
                "MARS_NONINTERACTIVE",
            }
        )
        {
            Assert.True(
                Read("windows", "common").Contains(name, StringComparison.Ordinal),
                $"scripts/windows/common.ps1 не объявляет {name}: интерактивный режим"
                    + " на Windows выключается или работает иначе, чем на Unix."
            );
        }

        foreach (
            var name in new[]
            {
                "mars_is_interactive",
                "mars_read_choice",
                "mars_read_text",
                "mars_confirm",
                "MARS_NONINTERACTIVE",
            }
        )
        {
            Assert.True(
                Read("unix", "common").Contains(name, StringComparison.Ordinal),
                $"scripts/unix/common.sh не объявляет {name}: интерактивный режим"
                    + " на Unix выключается или работает иначе, чем на Windows."
            );
        }

        foreach (var platform in Platforms)
        {
            Assert.Contains("mars_prompt.py", Read(platform, "common"), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Каждый интерактивный скрипт спрашивает через общего помощника и умеет не
    /// спрашивать.
    /// </summary>
    /// <remarks>
    /// Проверяется пара «умение вести диалог + хотя бы один вопрос»: скрипт с
    /// <c>Test-MarsInteractive</c>, но без вызова помощника ничего не спрашивает,
    /// а скрипт с вызовом, но без проверки, ждал бы клавиши в CI. Это проверка
    /// исходников; поведение самого помощника исполняет
    /// <c>Самопроверка_помощника_диалога_проходит</c>.
    /// </remarks>
    [Fact]
    public void Каждый_интерактивный_скрипт_стережёт_диалог_на_обеих_платформах()
    {
        foreach (var name in InteractiveScripts)
        {
            var windows = Read("windows", name);
            var unixText = Read("unix", name);

            Assert.True(
                windows.Contains("Test-MarsInteractive", StringComparison.Ordinal)
                    && WindowsPrompt().IsMatch(windows),
                $"{FileNameOf("windows", name)} не стережёт диалог помощником:"
                    + " в CI он будет ждать нажатия клавиши вечно."
            );

            Assert.True(
                unixText.Contains("mars_is_interactive", StringComparison.Ordinal)
                    && UnixPrompt().IsMatch(unixText),
                $"{FileNameOf("unix", name)} не стережёт диалог помощником:"
                    + " в CI он будет ждать нажатия клавиши вечно."
            );
        }
    }

    /// <summary>
    /// <c>env-sync</c> есть на обеих платформах и делегирует разбор одному
    /// Python-файлу.
    /// </summary>
    /// <remarks>
    /// Обёртки не разбирают файл окружения сами: значения и комментарии — это
    /// секреты и порядок строк, и две независимые реализации разошлись бы молча.
    /// <c>.bak</c> и <c>--force</c> — часть контракта: пересборка существующего
    /// файла без резервной копии или без явного согласия опасна. Это проверка
    /// исходников; сам генератор исполняет
    /// <c>Самопроверка_env_sync_проходит</c>.
    /// </remarks>
    [Fact]
    public void Env_sync_есть_на_обеих_платформах_и_делегирует_общему_помощнику()
    {
        foreach (var platform in Platforms)
        {
            Assert.True(
                Read(platform, "env-sync").Contains("env_sync.py", StringComparison.Ordinal),
                $"{FileNameOf(platform, "env-sync")} не зовёт scripts/env_sync.py:"
                    + " разбор файла окружения живёт в двух местах и разойдётся молча."
            );
        }

        var generator = Path.Combine(RepositoryRoot, "scripts", "env_sync.py");

        Assert.True(File.Exists(generator), "scripts/env_sync.py отсутствует.");

        var text = File.ReadAllText(generator);

        foreach (var name in new[] { "check", "sync", "--force", ".bak" })
        {
            Assert.True(
                text.Contains(name, StringComparison.Ordinal),
                $"scripts/env_sync.py не поддерживает {name}: сверка, пересборка с"
                    + " резервной копией или явное согласие пропали из контракта."
            );
        }
    }

    /// <summary>Действия и среды <c>env-sync</c> совпадают на обеих платформах.</summary>
    /// <remarks>
    /// Варианты меню несут описания, поэтому маркеры включают разделитель:
    /// пара «заголовок + описание» на одной платформе и на другой — это один и
    /// тот же набор действий и сред.
    /// </remarks>
    [Fact]
    public void Env_sync_предлагает_те_же_действия_и_среды_на_обеих_платформах()
    {
        var windows = Read("windows", "env-sync");
        var unix = Read("unix", "env-sync");

        foreach (var marker in new[] { "\"Check|", "\"Sync|", "\"dev|", "\"prod|", "\"all|" })
        {
            Assert.Contains(marker, windows, StringComparison.Ordinal);
            Assert.Contains(marker, unix, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Самопроверка общего помощника диалога проходит без терминала.
    /// </summary>
    /// <remarks>
    /// Поведенческая проверка: <c>--selftest</c> исполняет фильтр, переходы
    /// выделения, подтверждение и неинтерактивные значения. Без Python тест
    /// пропускается: помощник написан на нём, и сверять его копией на C# значило
    /// бы проверять копию.
    /// </remarks>
    [Fact]
    public void Самопроверка_помощника_диалога_проходит()
    {
        var python = FindPython();

        if (python is null)
        {
            Assert.Skip("python not available");
        }
        else
        {
            var result = RunPython(python, ["scripts/mars_prompt.py", "--selftest"]);

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("selftest: OK", result.Output + result.Error, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Самопроверка <c>env-sync</c> проходит без терминала.
    /// </summary>
    /// <remarks>
    /// Поведенческая проверка: <c>--selftest</c> исполняет разбор шаблонов и
    /// целей, повторный запуск, <c>.bak</c>, <c>--force</c> и паритет сред на
    /// временных каталогах. Репозиторий не трогается.
    /// </remarks>
    [Fact]
    public void Самопроверка_env_sync_проходит()
    {
        var python = FindPython();

        if (python is null)
        {
            Assert.Skip("python not available");
        }
        else
        {
            var result = RunPython(python, ["scripts/env_sync.py", "--selftest"]);

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("selftest: OK", result.Output + result.Error, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// С <c>MARS_NONINTERACTIVE=1</c> и закрытым stdin выбор сразу пишет значение
    /// по умолчанию.
    /// </summary>
    /// <remarks>
    /// Поведенческая проверка, а не текстовая: помощник запускается с закрытым
    /// stdin. Файл результата должен содержать ровно <c>B</c>, без перевода
    /// строки, а код возврата — 0; ожидание клавиши здесь означало бы зависший
    /// прогон.
    /// <para>
    /// Переменную окружения этот прогон не изолирует: закрытый stdin уже делает
    /// режим неинтерактивным. Отдельную ветку <c>disabled_by_env</c> исполняет
    /// <c>--selftest</c> помощника, а парный тест ниже повторяет тот же путь без
    /// переменной.
    /// </para>
    /// </remarks>
    [Fact]
    public void Выбор_с_переменной_окружения_и_закрытым_stdin_пишет_значение_по_умолчанию()
    {
        var python = FindPython();

        if (python is null)
        {
            Assert.Skip("python not available");
        }
        else
        {
            AssertPromptSelectDefaults(python, nonInteractiveEnvironment: true);
        }
    }

    /// <summary>
    /// С закрытым stdin и без переменной выбор тоже пишет значение по умолчанию.
    /// </summary>
    /// <remarks>
    /// Проверяется определение терминала, а не переменная: <c>NUL</c> и канал на
    /// Windows выглядят для <c>isatty</c> терминалом, поэтому помощник обязан
    /// спрашивать консольный handle. Запуск без переменной не должен ни ждать
    /// ввода, ни падать; тот же таймаут процесса превращает зависание в ошибку.
    /// </remarks>
    [Fact]
    public void Выбор_с_закрытым_stdin_пишет_значение_по_умолчанию()
    {
        var python = FindPython();

        if (python is null)
        {
            Assert.Skip("python not available");
        }
        else
        {
            AssertPromptSelectDefaults(python, nonInteractiveEnvironment: false);
        }
    }

    /// <summary>Выбор без терминала: код 0 и ровно значение по умолчанию в файле.</summary>
    private static void AssertPromptSelectDefaults(
        PythonInterpreter python,
        bool nonInteractiveEnvironment
    )
    {
        var directory = Path.Combine(
            RepositoryRoot,
            "TestResults",
            "prompt-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(directory);

        try
        {
            var output = Path.Combine(directory, "choice.txt");

            var result = RunPython(
                python,
                [
                    "scripts/mars_prompt.py",
                    "select",
                    "--title",
                    "T",
                    "--option",
                    "A",
                    "--option",
                    "B",
                    "--default",
                    "B",
                    "--output",
                    output,
                ],
                nonInteractiveEnvironment
            );

            Assert.Equal(0, result.ExitCode);
            Assert.Equal("B", File.ReadAllText(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Неинтерактивный выбор с описаниями пишет в результат только заголовок.
    /// </summary>
    /// <remarks>
    /// Вариант для генератора — <c>заголовок&lt;TAB&gt;описание</c>. Без терминала
    /// помощник обязан вернуть первый вариант (<c>A</c>) без табуляции и текста
    /// описания: описание — подсказка меню, а не значение, которое получит
    /// вызывающий скрипт. Значения по умолчанию здесь нет намеренно: с ним
    /// <c>noninteractive_select</c> вернул бы его, не разобрав варианты, и
    /// разбиение по табуляции осталось бы непроверенным.
    /// </remarks>
    [Fact]
    public void Выбор_с_описаниями_неинтерактивно_пишет_только_заголовок()
    {
        var python = FindPython();

        if (python is null)
        {
            Assert.Skip("python not available");
            return;
        }

        var directory = Path.Combine(
            RepositoryRoot,
            "TestResults",
            "prompt-desc-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(directory);

        try
        {
            var output = Path.Combine(directory, "choice.txt");

            var result = RunPython(
                python,
                [
                    "scripts/mars_prompt.py",
                    "select",
                    "--title",
                    "T",
                    "--option",
                    "A\tописание A",
                    "--option",
                    "B\tописание B",
                    "--output",
                    output,
                ]
            );

            Assert.Equal(0, result.ExitCode);
            Assert.Equal("A", File.ReadAllText(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// PowerShell-обёртка возвращает заголовок варианта, а описание оставляет
    /// подсказке меню.
    /// </summary>
    /// <remarks>
    /// Поведенческая проверка: крошечный скрипт подключает <c>common.ps1</c>,
    /// включает <c>MARS_NONINTERACTIVE</c> и зовёт <c>Read-MarsChoice</c> с
    /// вариантами <c>Up|…</c>/<c>Down|…</c>. Неинтерактивно значение по
    /// умолчанию — <c>Down</c>, без него — первый вариант <c>Up</c>; разделитель
    /// <c>|</c> в результат попасть не должен.
    /// </remarks>
    [Fact]
    public void PowerShell_выбор_возвращает_заголовок_без_описания()
    {
        var common = Path.Combine(ScriptsRoot("windows"), "common.ps1");
        var directory = Path.Combine(
            RepositoryRoot,
            "TestResults",
            "prompt-ps-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(directory);

        try
        {
            var probe = Path.Combine(directory, "probe.ps1");
            File.WriteAllText(
                probe,
                "$env:MARS_NONINTERACTIVE = '1'\n"
                    + $". {QuotePowerShell(common)}\n"
                    + "$withDefault = Read-MarsChoice -Prompt x"
                    + " -Option @(\"Up|поднять\", \"Down|погасить\") -Default \"Down\"\n"
                    + "$withoutDefault = Read-MarsChoice -Prompt x"
                    + " -Option @(\"Up|поднять\", \"Down|погасить\")\n"
                    + "Write-Output $withDefault\n"
                    + "Write-Output $withoutDefault\n"
            );

            var result = RunPowerShell($"& {QuotePowerShell(probe)}");

            if (result is null)
            {
                Assert.Skip("PowerShell not available");
                return;
            }

            Assert.Equal(0, result.ExitCode);

            var lines = result.Output.Split(
                ['\r', '\n'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );

            Assert.Equal(2, lines.Length);
            Assert.Equal("Down", lines[0]);
            Assert.Equal("Up", lines[1]);
            Assert.DoesNotContain("|", result.Output, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// bash-обёртка возвращает заголовок варианта, а описание оставляет
    /// подсказке меню.
    /// </summary>
    /// <remarks>
    /// Зеркало PowerShell-проверки: <c>common.sh</c> подключается с
    /// <c>MARS_SCRIPT_DIR</c> и <c>MARS_NONINTERACTIVE=1</c>, затем
    /// <c>mars_read_choice</c> зовётся с вариантами <c>up|…</c>/<c>down|…</c>.
    /// Без значения по умолчанию выходит первый вариант <c>up</c>, с
    /// <c>down</c> — <c>down</c>. Тест идёт только там, где есть bash: unix-скрипты
    /// на Windows не исполняются.
    /// </remarks>
    [Fact]
    public void Bash_выбор_возвращает_заголовок_без_описания()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("bash not available");
            return;
        }

        var script =
            "set -e\n"
            + $"export MARS_SCRIPT_DIR={QuotePosix(ScriptsRoot("unix"))}\n"
            + "export MARS_NONINTERACTIVE=1\n"
            + $". {QuotePosix(Path.Combine(ScriptsRoot("unix"), "common.sh"))}\n"
            + "a=\"$(mars_read_choice t \"\" no \"up|поднять\" \"down|погасить\")\"\n"
            + "b=\"$(mars_read_choice t down no \"up|поднять\" \"down|погасить\")\"\n"
            + "printf '%s\\n' \"$a\" \"$b\"\n";

        var result = RunBash(script);

        Assert.NotNull(result);
        Assert.Equal(0, result!.ExitCode);

        var lines = result.Output.Split(
            ['\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        Assert.Equal(2, lines.Length);
        Assert.Equal("up", lines[0]);
        Assert.Equal("down", lines[1]);
        Assert.DoesNotContain("|", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// Типовые статические варианты меню несут одинаковые описания на обеих
    /// платформах.
    /// </summary>
    /// <remarks>
    /// Проверка исходников, а не поведения: она ловит вариант, у которого
    /// описание пропало или разошлось при правке, и не требует запускать
    /// интерактивный диалог. Набор намеренно небольшой — по одному характерному
    /// варианту из разных групп скриптов: стенд, сборка, миграции, релиз,
    /// окружение и порты.
    /// <para>
    /// Заголовки платформы различают регистром (<c>Up</c> и <c>up</c>), поэтому
    /// сравниваются не пары целиком, а множества описаний
    /// (<c>Заголовок|Описание</c> — описание после первого <c>|</c>), с
    /// регистрозависимым сравнением. Пропавшее, пустое или иначе
    /// сформулированное описание делает множества разными.
    /// </para>
    /// </remarks>
    [Theory]
    [InlineData("stack")]
    [InlineData("build")]
    [InlineData("migrate")]
    [InlineData("release")]
    [InlineData("env-sync")]
    [InlineData("ports")]
    public void Типовые_варианты_меню_несут_те_же_описания_на_обеих_платформах(string name)
    {
        var windows = MenuDescriptions("windows", name);
        var unix = MenuDescriptions("unix", name);

        Assert.NotEmpty(windows);
        Assert.Equal(windows, unix);
    }

    /// <summary>
    /// Множество описаний литералов <c>Заголовок|Описание</c> в скрипте.
    /// </summary>
    /// <remarks>
    /// Литерал варианта — строка в кавычках, где <c>|</c> окружён непробельными
    /// символами: это и есть формат меню. Условие отсекает конвейеры bash и
    /// соседние строки в кавычках, где <c>|</c> — разделитель команд, а не
    /// граница описания.
    /// </remarks>
    private static SortedSet<string> MenuDescriptions(string platform, string name)
    {
        var descriptions = new SortedSet<string>(StringComparer.Ordinal);

        foreach (Match match in MenuOptionLiteral().Matches(Read(platform, name)))
        {
            var literal = match.Groups["literal"].Value;
            descriptions.Add(literal.Substring(literal.IndexOf('|') + 1));
        }

        return descriptions;
    }

    /// <summary>
    /// Отмена в <c>mars_read_choice</c>/<c>mars_read_text</c> возвращает 130,
    /// оставляет stdout пустым и пишет «Отменено.» в stderr.
    /// </summary>
    /// <remarks>
    /// Регрессия из ревью: при отмене диалога под <c>set -e</c> присваивание
    /// <c>out="$(…)"</c> обязано прервать скрипт кодом 130, а уведомление не
    /// должно попасть в stdout — иначе вызывающий принял бы его за выбранное
    /// значение. Поддельный <c>python3</c> в начале PATH выходит кодом 3, как
    /// настоящий помощник при Esc/Ctrl-C. Тест идёт только там, где есть bash:
    /// unix-скрипты на Windows не исполняются.
    /// </remarks>
    [Fact]
    public void Отмена_в_помощниках_диалога_возвращает_130_и_пустой_stdout()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("bash not available");
            return;
        }

        var directory = Path.Combine(
            Path.GetTempPath(),
            "mars-cancel-" + Guid.NewGuid().ToString("N")
        );
        var fakeBin = Path.Combine(directory, "bin");
        Directory.CreateDirectory(fakeBin);

        try
        {
            // python_cmd ищет python3 первым: подделка в начале PATH перекрывает
            // настоящий интерпретатор, и помощник получает отмену.
            var fakePython = Path.Combine(fakeBin, "python3");
            File.WriteAllText(fakePython, "#!/bin/sh\nexit 3\n");
            File.SetUnixFileMode(
                fakePython,
                UnixFileMode.UserRead
                    | UnixFileMode.UserWrite
                    | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead
                    | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherRead
                    | UnixFileMode.OtherExecute
            );

            AssertPromptCancellation("mars_read_choice t d no a b", fakeBin);
            AssertPromptCancellation("mars_read_text t d", fakeBin);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Запускает вызов помощника под <c>set -e</c> и проверяет отмену.
    /// </summary>
    /// <remarks>
    /// stdin процесса — канал, поэтому настоящий <c>[ -t 0 ]</c> ложно; для
    /// проверки ветки отмены помощник объявляется интерактивным. Само
    /// определение терминала проверяют тесты <c>Выбор_*</c>.
    /// </remarks>
    private static void AssertPromptCancellation(string call, string fakeBin)
    {
        var common = Path.Combine(ScriptsRoot("unix"), "common.sh");
        var script =
            "set -e\n"
            + $"export MARS_SCRIPT_DIR={QuotePosix(ScriptsRoot("unix"))}\n"
            + "unset MARS_NONINTERACTIVE\n"
            + $". {QuotePosix(common)}\n"
            + "mars_is_interactive() { return 0; }\n"
            + $"export PATH={QuotePosix(fakeBin)}:\"$PATH\"\n"
            + $"out=\"$({call})\"\n"
            + "echo \"rc=$? out=[$out]\"\n";

        // Переменную окружения убираем явно: закрытый stdin не должен дополняться
        // MARS_NONINTERACTIVE, иначе помощник ушёл бы в неинтерактивную ветку.
        var result = RunBash(script, nonInteractiveEnvironment: false);

        Assert.NotNull(result);
        Assert.Equal(130, result!.ExitCode);
        Assert.Equal(string.Empty, result.Output);
        Assert.Contains("Отменено.", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Отменено.", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Строка в одинарных кавычках для bash.</summary>
    private static string QuotePosix(string value) =>
        "'" + value.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'";

    /// <summary>Строка в одинарных кавычках для PowerShell.</summary>
    private static string QuotePowerShell(string value) =>
        "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    /// <summary>
    /// Общий помощник диалога и <c>env-sync</c> не содержат путей машины.
    /// </summary>
    /// <remarks>
    /// Эти файлы лежат в <c>scripts/</c>, а не в <c>scripts/windows</c> и
    /// <c>scripts/unix</c>, поэтому общая проверка отсутствия путей машины их не
    /// видит. Путь, зашитый на машину автора, ломает и меню, и пересборку
    /// окружения у всех остальных.
    /// </remarks>
    [Theory]
    [InlineData("D:\\")]
    [InlineData("C:\\Users")]
    [InlineData("/home/")]
    [InlineData("/Users/")]
    [InlineData("/mnt/c/")]
    public void Общий_помощник_и_env_sync_не_содержат_путей_машины(string machinePath)
    {
        foreach (var name in new[] { "mars_prompt.py", "env_sync.py" })
        {
            var path = Path.Combine(RepositoryRoot, "scripts", name);

            Assert.True(File.Exists(path), $"scripts/{name} отсутствует.");

            Assert.False(
                File.ReadAllText(path).Contains(machinePath, StringComparison.OrdinalIgnoreCase),
                $"scripts/{name} содержит путь машины: {machinePath}."
                    + " Скрипт с таким путём работает только у автора."
            );
        }
    }

    /// <summary>
    /// Скрипт тестов обязан оставаться в синтаксисе MTP.
    /// </summary>
    /// <remarks>
    /// Проверяется не подстрока <c>--filter</c> (она есть внутри
    /// <c>--filter-class</c>), а именно одиночный <c>--filter</c> — тот самый
    /// VSTest-видовый фильтр, который находит ноль тестов и выходит с кодом 8.
    /// </remarks>
    [Fact]
    public void Скрипт_тестов_не_использует_фильтр_вида_vstest()
    {
        foreach (var platform in Platforms)
        {
            var text = Read(platform, "test");
            var file = FileNameOf(platform, "test");

            var offender = StandaloneFilter()
                .Matches(text)
                .Select(match => match.Value)
                .FirstOrDefault();

            Assert.True(
                offender is null,
                $"{file} передаёт фильтр как `{offender}`. Так фильтр находит ноль тестов"
                    + " и завершается кодом 8 — это выглядит как «тестов нет», а не как ошибка."
                    + " Для MTP опции идут после `--`: --filter-class, --filter-method,"
                    + " --filter-namespace, --filter-trait."
            );

            Assert.Contains("--filter-class", text, StringComparison.Ordinal);
            Assert.Contains("--filter-method", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Фильтры coverlet в unix-скрипте те же, что в каноническом скрипте для
    /// Windows.
    /// </summary>
    /// <remarks>
    /// Unix-версии покрытия нет в <c>.github/scripts</c>, она живёт в
    /// <c>scripts/unix</c>, и её единственный способ остаться сравнимой с CI —
    /// повторять значения из <c>.github/scripts/coverage-local.ps1</c>. Значения
    /// берутся оттуда, а не зашиты в тест: иначе проверка защищала бы от
    /// расхождения с копией, а не с оригиналом.
    /// </remarks>
    [Fact]
    public void Фильтры_покрытия_unix_совпадают_с_каноническими()
    {
        var canonical = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(
                ".github",
                "scripts",
                "coverage-local.ps1"
            )
        );

        var unix = Read("unix", "coverage");

        foreach (
            var name in CoverletFilter()
                .Matches(canonical)
                .Select(match => match.Groups["value"].Value)
        )
        {
            Assert.True(
                unix.Contains(name, StringComparison.Ordinal),
                $"scripts/unix/coverage.sh не повторяет фильтр покрытия {name} из coverage-local.ps1."
                    + " Локальное покрытие перестанет быть сравнимым с CI, и это будет выглядеть"
                    + " как правдоподобный процент."
            );
        }
    }

    [Fact]
    public void Windows_скрипт_покрытия_делегирует_каноническому()
    {
        Assert.Contains(
            "coverage-local.ps1",
            Read("windows", "coverage"),
            StringComparison.Ordinal
        );
    }

    /// <summary>
    /// Покрытие фронтенда запускается с обеих платформ одной и той же командой.
    /// </summary>
    /// <remarks>
    /// <c>--testTimeout=60000</c> обязателен: инструментация покрытия выводит
    /// часть существующих тестов за общий таймаут 15 с из <c>vitest.config.ts</c>,
    /// и прогон без него падает на таймауте — то есть выглядит как сломанный
    /// фронтенд, а не как отложенный порог. <c>SKIP_STORYBOOK_VITEST</c> оставляет
    /// прогон модульным: без него vitest поднимает сюжеты Storybook и качает
    /// Chromium. Каталог отчёта берётся из <c>vitest.config.ts</c>, а не зашит в
    /// тест: разойдясь с конфигом, скрипт сообщал бы путь к несуществующему
    /// отчёту.
    /// </remarks>
    [Fact]
    public void Покрытие_фронтенда_запускается_одинаково_на_обеих_платформах()
    {
        var config = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(
                "src",
                "MARS.ClientUi",
                "vitest.config.ts"
            )
        );
        var reportsDirectory = VitestReportsDirectory().Match(config);

        Assert.True(
            reportsDirectory.Success,
            "vitest.config.ts не задаёт reportsDirectory: скрипты не могут знать, где лежит отчёт."
        );

        var directory = reportsDirectory.Groups["value"].Value;

        foreach (var platform in Platforms)
        {
            var text = Read(platform, "coverage");
            var file = FileNameOf(platform, "coverage");
            var frontendFlag = platform == "windows" ? "[switch]$Frontend" : "--frontend)";
            var allFlag = platform == "windows" ? "[switch]$All" : "--all)";
            var skipStorybook =
                platform == "windows"
                    ? "$env:SKIP_STORYBOOK_VITEST = \"1\""
                    : "SKIP_STORYBOOK_VITEST=1";

            Assert.True(
                text.Contains(frontendFlag, StringComparison.Ordinal),
                $"{file} не принимает флаг покрытия фронтенда ({frontendFlag}):"
                    + " на этой платформе замер остаётся доступным только для .NET."
            );

            Assert.True(
                text.Contains(allFlag, StringComparison.Ordinal),
                $"{file} не принимает флаг «.NET и фронтенд» ({allFlag}):"
                    + " «вместе» остаётся ручным запуском двух команд."
            );

            Assert.True(
                text.Contains(skipStorybook, StringComparison.Ordinal),
                $"{file} не выставляет {skipStorybook}: vitest поднимет Storybook и будет"
                    + " качать Chromium вместо модульных тестов."
            );

            // Команда целиком, а не набор флагов где-нибудь в файле: без `run`
            // vitest остаётся в режиме наблюдения и скрипт не завершается, а без
            // `--testTimeout=60000` падает на таймауте инструментированных тестов.
            var command =
                platform == "windows"
                    ? "\"vitest\", \"run\", \"--coverage\", \"--testTimeout=60000\""
                    : "npx vitest run --coverage --testTimeout=60000";

            Assert.True(
                text.Contains(command, StringComparison.Ordinal),
                $"{file} не запускает `{command}`: одноразовый прогон с покрытием и"
                    + " поднятым таймаутом — единственная форма, которая завершается."
            );

            Assert.True(
                text.Contains($"{directory}/index.html", StringComparison.Ordinal)
                    && text.Contains(
                        $"{directory}/coverage-summary.json",
                        StringComparison.Ordinal
                    ),
                $"{file} не сообщает пути отчётов в {directory}/: каталог обязан совпадать"
                    + " с reportsDirectory в vitest.config.ts, иначе человек ищет отчёт"
                    + " там, где его нет."
            );

            // «Только фронтенд» не должен доходить до .NET-части: иначе режим
            // падает из-за канонического скрипта покрытия, который не зовёт.
            if (platform == "windows")
            {
                Assert.Contains(
                    "$runDotnet = -not [bool]$Frontend",
                    text,
                    StringComparison.Ordinal
                );
            }
            else
            {
                var frontendBranch = text.IndexOf(
                    "if [ \"$frontend\" = \"yes\" ]; then",
                    StringComparison.Ordinal
                );
                var dotnetLeg = text.IndexOf("need_cmd dotnet", StringComparison.Ordinal);

                Assert.True(
                    frontendBranch >= 0 && dotnetLeg > frontendBranch,
                    $"{file} запускает .NET-часть до выхода по --frontend:"
                        + " «только фронтенд» на деле трогает dotnet."
                );
            }

            // Красный порог обязан дойти до вызывающего: `|| true` или
            // проглоченный код вернули бы успех при непройденном гейте.
            Assert.DoesNotContain("run_frontend_coverage || true", text, StringComparison.Ordinal);

            var propagation =
                platform == "windows"
                    ? "if ($frontendExit -ne 0) {"
                    : "run_frontend_coverage || exit $?";

            Assert.True(
                text.Contains(propagation, StringComparison.Ordinal),
                $"{file} не передаёт ненулевой код фронтенд-покрытия вызывающему:"
                    + " красный порог выглядел бы как успешный прогон."
            );

            if (platform == "windows")
            {
                Assert.Contains("exit $frontendExit", text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Скрипт_релиза_берёт_список_образов_из_workflow()
    {
        foreach (var platform in Platforms)
        {
            var text = Read(platform, "release");

            Assert.True(
                text.Contains("release-microservices.yml", StringComparison.Ordinal),
                $"Скрипт релиза {platform} не читает матрицу публикации."
                    + " Зашитый список однажды разойдётся с workflow — молча, как разошлась сводка релиза."
            );
        }
    }

    [Fact]
    public void Скрипт_релиза_не_пушит_без_явного_указания()
    {
        foreach (var platform in Platforms)
        {
            var text = Read(platform, "release");
            var file = FileNameOf(platform, "release");
            var marker = platform == "windows" ? "[switch]$Push" : "--push) push=";

            Assert.True(
                text.Contains(marker, StringComparison.Ordinal),
                $"{file} не объявляет явный переключатель публикации ({marker})."
                    + " Без него образы публиковались бы тем же запуском, который их собирает."
            );
        }
    }

    /// <summary>
    /// Диалог публикации задаёт одинаковые вопросы на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Тексты диалога — единственное место, где человек решает, публиковать ли
    /// необратимый результат. Разошедшиеся формулировки не ломают ни один
    /// скрипт: каждая платформа продолжает работать, и расхождение всплывает
    /// только на машине другой ОС — либо после ответа не на тот вопрос, когда
    /// публикация уже началась. Поэтому тексты сверяются посимвольно в обоих
    /// файлах, а не в одном из них.
    /// </remarks>
    [Fact]
    public void Скрипт_релиза_спрашивает_публикацию_одинаково_на_обеих_платформах()
    {
        string[] texts =
        [
            "Запушить тег в origin?",
            "Запушить образы в registry?",
            "Пуш тега запустит release-microservices.yml и опубликует образы.",
            "Образы будут отправлены в GHCR.",
            "Подтвердить публикацию тега?",
            "Подтвердить публикацию в registry?",
            "Тег уйдёт в origin; повторная публикация под тем же тегом перетирает образы.",
            "Загрузка образов в registry необратима.",
        ];

        foreach (var platform in Platforms)
        {
            var text = Read(platform, "release");
            var file = FileNameOf(platform, "release");

            foreach (var expected in texts)
            {
                Assert.True(
                    text.Contains(expected, StringComparison.Ordinal),
                    $"{file} не содержит текст диалога публикации «{expected}»."
                        + " На этой платформе человек ответит на другую формулировку,"
                        + " чем на соседней ОС, и расхождение не заметит ни один скрипт."
                );
            }
        }
    }

    /// <summary>
    /// Вопрос о публикации по умолчанию отвечает «нет» на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Проверяется форма вызова, а не комментарий: при другом значении по
    /// умолчанию простой Enter публикует образы или тег. Публикация необратима,
    /// поэтому ошибка в значении по умолчанию — это не лишний вопрос, а
    /// опубликованный релиз, которого никто не подтверждал. Комментарий «по
    /// умолчанию нет» может остаться правдой при уже изменённом поведении,
    /// поэтому тест читает фактические аргументы вызова.
    /// </remarks>
    [Fact]
    public void Вопрос_публикации_по_умолчанию_отвечает_нет()
    {
        foreach (var platform in Platforms)
        {
            var file = FileNameOf(platform, "release");
            var call =
                platform == "windows"
                    ? "$Push = Read-MarsConfirm -Prompt $publishPrompt"
                        + " -Message $publishMessage -DefaultYes:$false"
                    : "mars_confirm \"$publish_title\" \"no\" \"$publish_message\"";

            Assert.True(
                Read(platform, "release").Contains(call, StringComparison.Ordinal),
                $"{file} не задаёт вопрос о публикации вызовом «{call}»."
                    + " Другое значение по умолчанию означает, что Enter публикует"
                    + " необратимый результат без явного согласия."
            );
        }
    }

    /// <summary>
    /// Отсутствие флага публикации определяется его отсутствием, а не ложным
    /// значением.
    /// </summary>
    /// <remarks>
    /// Значения <c>$Push = $false</c> и <c>push="no"</c> неотличимы от «флаг не
    /// передан», поэтому проверка по значению либо не задавала бы вопрос никогда,
    /// либо задавала бы его при явном <c>-Push:$false</c>. Отдельный признак
    /// «флаг видели» — единственное, что отличает намеренное молчание от
    /// забытого флага; его потеря возвращает тихую публикацию или тихое молчание,
    /// и оба исхода выглядят как нормальная работа.
    /// </remarks>
    [Fact]
    public void Отсутствие_флага_публикации_отличается_от_ложного_значения()
    {
        var windows = Read("windows", "release");
        var unix = Read("unix", "release");

        Assert.True(
            windows.Contains(
                "-not $PSBoundParameters.ContainsKey(\"Push\")",
                StringComparison.Ordinal
            ),
            $"{FileNameOf("windows", "release")} не проверяет наличие параметра Push через"
                + " $PSBoundParameters: проверка по значению не отличит забытый флаг от"
                + " -Push:$false."
        );

        Assert.True(
            unix.Contains("[ \"$push_set\" = \"no\" ]", StringComparison.Ordinal),
            $"{FileNameOf("unix", "release")} не проверяет push_set: без отдельного признака"
                + " «--push видели» значение push=\"no\" не отличить от отсутствия флага."
        );

        Assert.True(
            unix.Contains("--push) push=\"yes\"; push_set=\"yes\"", StringComparison.Ordinal),
            $"{FileNameOf("unix", "release")} не выставляет push_set=\"yes\" в ветке --push:"
                + " тогда вопрос о публикации задаётся и при явном флаге."
        );
    }

    /// <summary>
    /// Финальное подтверждение публикации остаётся вторым барьером на обеих
    /// платформах.
    /// </summary>
    /// <remarks>
    /// Новый вопрос отвечает за намерение, а необратимость закрывает отдельное
    /// подтверждение. Если второй барьер заменить первым, диалог станет короче на
    /// один Enter — и этот Enter остаётся единственным между сборкой и
    /// перезаписью образов в registry. Порядок проверяется по позиции текста в
    /// файле, чтобы подтверждение нельзя было оставить только в комментарии.
    /// </remarks>
    [Fact]
    public void Финальное_подтверждение_публикации_остаётся_вторым_барьером()
    {
        (string Publish, string Confirm)[] gates =
        [
            ("Запушить тег в origin?", "Подтвердить публикацию тега?"),
            ("Запушить образы в registry?", "Подтвердить публикацию в registry?"),
        ];

        foreach (var platform in Platforms)
        {
            var text = Read(platform, "release");
            var file = FileNameOf(platform, "release");

            foreach (var (publish, confirm) in gates)
            {
                var publishIndex = text.IndexOf(publish, StringComparison.Ordinal);
                var confirmIndex = text.IndexOf(confirm, StringComparison.Ordinal);

                Assert.True(
                    confirmIndex >= 0,
                    $"{file} не содержит финальное подтверждение «{confirm}»."
                        + " Первый вопрос уточняет намерение, второй закрывает"
                        + " необратимость; без него публикация не подтверждена."
                );

                Assert.True(
                    confirmIndex > publishIndex,
                    $"{file} ставит «{confirm}» раньше «{publish}»: подтверждение"
                        + " перестало быть вторым барьером после вопроса о намерении."
                );
            }
        }
    }

    /// <summary>
    /// Отказ на втором барьере отменяет публикацию на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Проверяется следствие ответа, а не только текст вопроса. Если push
    /// остаётся включённым после «нет», публикация продолжается вопреки ответу, и
    /// скрипт при этом выглядит исправным. Тексты промптов стерегут отдельные
    /// тесты, здесь закреплено то, что происходит после ответа.
    /// </remarks>
    [Fact]
    public void Отказ_на_втором_барьере_отменяет_публикацию()
    {
        var windows = Read("windows", "release");
        var windowsCall =
            "if (-not (Read-MarsConfirm -Prompt $confirmPrompt -Message $confirmMessage"
            + " -DefaultYes:$false)) {";
        var windowsCallIndex = windows.IndexOf(windowsCall, StringComparison.Ordinal);

        Assert.True(
            windowsCallIndex >= 0,
            $"{FileNameOf("windows", "release")} не подтверждает публикацию вторым вызовом"
                + " Read-MarsConfirm с -DefaultYes:$false: Enter на втором барьере публикует"
                + " необратимый результат без явного согласия."
        );

        var windowsCancelIndex = windows.IndexOf(
            "$Push = $false",
            windowsCallIndex,
            StringComparison.Ordinal
        );

        Assert.True(
            windowsCancelIndex > windowsCallIndex,
            $"{FileNameOf("windows", "release")} не сбрасывает $Push после отказа на втором"
                + " барьере: публикация продолжится, хотя человек ответил «нет»."
        );

        var unix = Read("unix", "release");
        var unixCall = "if ! mars_confirm \"$confirm_title\" \"no\" \"$confirm_message\"; then";
        var unixCallIndex = unix.IndexOf(unixCall, StringComparison.Ordinal);

        Assert.True(
            unixCallIndex >= 0,
            $"{FileNameOf("unix", "release")} не проверяет ответ на второе подтверждение через"
                + " if ! mars_confirm с \"no\": отказ не попадает в отрицательную ветку."
        );

        var unixCancelIndex = unix.IndexOf(
            "push=\"no\"",
            unixCallIndex + unixCall.Length,
            StringComparison.Ordinal
        );

        Assert.True(
            unixCancelIndex > unixCallIndex,
            $"{FileNameOf("unix", "release")} не выставляет push=\"no\" после отказа на втором"
                + " барьере: публикация продолжится, хотя человек ответил «нет»."
        );
    }

    /// <summary>
    /// Тексты диалога стоят в ветке своего действия на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Порядок текстов в файле сам по себе ничего не доказывает: если поменять
    /// местами тела ветвей Tag и Images, вопрос о теге прозвучит перед сборкой
    /// образов, а вопрос о registry — перед пушем тега. Поэтому проверяется не
    /// только «текст тега раньше текста образов», но и то, что между условием
    /// ветки и её else стоит именно текст тега.
    /// </remarks>
    [Fact]
    public void Тексты_диалога_стоят_в_ветке_своего_действия()
    {
        (string Tag, string Images)[] texts =
        [
            ("Запушить тег в origin?", "Запушить образы в registry?"),
            ("Подтвердить публикацию тега?", "Подтвердить публикацию в registry?"),
        ];

        foreach (var platform in Platforms)
        {
            var text = Read(platform, "release");
            var file = FileNameOf(platform, "release");
            var tagBranch =
                platform == "windows"
                    ? "if ($Action -eq \"Tag\") {"
                    : "if [ \"$action\" = \"tag\" ]; then";
            var imagesBranch = platform == "windows" ? "else {" : "else";
            var from = 0;

            foreach (var (tag, images) in texts)
            {
                var branchIndex = text.IndexOf(tagBranch, from, StringComparison.Ordinal);
                var elseIndex =
                    branchIndex < 0
                        ? -1
                        : text.IndexOf(imagesBranch, branchIndex, StringComparison.Ordinal);
                var tagIndex = text.IndexOf(tag, StringComparison.Ordinal);
                var imagesIndex = text.IndexOf(images, StringComparison.Ordinal);

                Assert.True(
                    branchIndex >= 0
                        && elseIndex > branchIndex
                        && tagIndex > branchIndex
                        && tagIndex < elseIndex,
                    $"{file} держит «{tag}» вне ветки Tag: текст переехал к образам,"
                        + " и человек ответит на вопрос о теге перед публикацией образов."
                );

                Assert.True(
                    imagesIndex > elseIndex,
                    $"{file} держит «{images}» вне ветки образов: человек ответит на"
                        + " вопрос о registry перед пушем тега."
                );

                from = elseIndex;
            }
        }
    }

    [Fact]
    public void Скрипт_пуша_ветки_не_сливает_её()
    {
        foreach (var platform in Platforms)
        {
            foreach (
                var line in Read(platform, "pr")
                    .Replace("\r\n", "\n", StringComparison.Ordinal)
                    .Split('\n')
            )
            {
                var command = line.TrimStart();

                // Строки-комментарии и Write-Note про merge есть и должны быть:
                // запрещено именно выполнение команды, а не упоминание.
                Assert.False(
                    MergeCommand().IsMatch(command),
                    $"{FileNameOf(platform, "pr")} выполняет merge: {command}."
                        + " Merge — решение владельца, скрипт открывает PR и на этом останавливается."
                );
            }
        }
    }

    /// <summary>
    /// У запуска сервиса на хосте один и тот же вход на обеих платформах:
    /// пересобрать профиль, поднять инфраструктуру, запустить сервис.
    /// </summary>
    /// <remarks>
    /// Проверяется наличие переключателя, а не его поведение: скрипты не входят ни
    /// в сборку, ни в тестовую матрицу, поэтому «на unix флага нет» не увидит
    /// никто. Платформа без <c>-Run</c> — это инструкция, работающая у половины
    /// команды, и обнаруживается уже на чужой машине.
    /// </remarks>
    [Fact]
    public void Запуск_сервиса_на_хосте_есть_на_обеих_платформах()
    {
        foreach (var platform in Platforms)
        {
            var text = Read(platform, "local");
            var file = FileNameOf(platform, "local");
            var marker = platform == "windows" ? "[string]$Run" : "--run)";

            Assert.True(
                text.Contains(marker, StringComparison.Ordinal),
                $"{file} не принимает сервис для запуска ({marker}). Без этого шаг"
                    + " «поднять инфраструктуру и запустить» остаётся ручной инструкцией."
            );

            Assert.True(
                text.Contains("--launch-profile", StringComparison.Ordinal),
                $"{file} не передаёт профиль запуска сервису: F5 берёт MARS.Local из"
                    + " launchSettings.json, а `dotnet run` требует его явно."
            );

            // Фаза базы и брокера обязана ждать готовности: сервис идёт в миграции
            // сразу за ней, а на холодном томе postgres отвечает не сразу.
            Assert.Contains("--wait", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Проверка паритета ключей файла окружения есть на обеих платформах и стоит
    /// до compose.
    /// </summary>
    /// <remarks>
    /// Отставший файл окружения compose не ломает: он подставляет пустую строку, и
    /// стенд поднимается со случайным хост-портом. Проверка, стоящая после
    /// compose, сообщила бы об этом уже по факту — то есть её можно было бы и не
    /// писать.
    /// </remarks>
    [Fact]
    public void Проверка_паритета_файла_окружения_идёт_до_compose()
    {
        foreach (var platform in Platforms)
        {
            var name =
                platform == "windows" ? "Test-MarsEnvironmentFileParity" : "test_env_file_parity";
            var common = Read(platform, "common");
            var stack = Read(platform, "stack");

            Assert.True(
                common.Contains(name, StringComparison.Ordinal),
                $"{FileNameOf(platform, "common")} не объявляет {name}: правка шаблона"
                    + " окружения разойдётся с файлом стенда молча."
            );

            var call = stack.IndexOf(name, StringComparison.Ordinal);
            var compose =
                platform == "windows"
                    ? stack.IndexOf("Invoke-MarsToolOrFail", StringComparison.Ordinal)
                    : stack.IndexOf("run_or_fail docker", StringComparison.Ordinal);

            Assert.True(
                call >= 0 && compose >= 0 && call < compose,
                $"{FileNameOf(platform, "stack")} не зовёт {name} до compose."
                    + " Так проверка сообщит о пустом порте после того, как стенд уже поднялся."
            );

            // Запуск сервиса на хосте — второй вход в ту же среду: поднимая её без
            // проверки, он повторяет ровно тот же отказ.
            Assert.True(
                Read(platform, "local").Contains(name, StringComparison.Ordinal),
                $"{FileNameOf(platform, "local")} поднимает инфраструктуру без {name}."
            );
        }
    }

    /// <summary>
    /// Списки автостарта инфраструктуры совпадают на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Значения читаются из текста скриптов, а не зашиты в тест: он должен ловить
    /// расхождение платформ, а не сверять каждую с копией внутри себя. Совпадение
    /// с <c>scripts/local-launch.conf</c> (откуда те же списки читает C#-бутстрап)
    /// проверяет <c>LocalLaunchSettingsTests</c>.
    /// </remarks>
    [Fact]
    public void Списки_автостарта_инфраструктуры_совпадают_на_обеих_платформах()
    {
        var services = new List<List<string>>();
        var background = new List<List<string>>();
        var timeouts = new List<string>();

        foreach (var platform in Platforms)
        {
            var text = Read(platform, "common");
            var serviceRegex = platform == "windows" ? InfraPsServices() : InfraShServices();
            var backgroundRegex =
                platform == "windows" ? InfraPsBackgroundServices() : InfraShBackgroundServices();
            var timeoutRegex = platform == "windows" ? InfraPsTimeout() : InfraShTimeout();

            Assert.True(
                serviceRegex.IsMatch(text)
                    && backgroundRegex.IsMatch(text)
                    && timeoutRegex.IsMatch(text),
                $"{FileNameOf(platform, "common")} не объявляет списки автостарта инфраструктуры."
            );

            services.Add(SplitList(serviceRegex.Match(text).Groups["value"].Value));
            background.Add(SplitList(backgroundRegex.Match(text).Groups["value"].Value));
            timeouts.Add(timeoutRegex.Match(text).Groups["value"].Value);
        }

        Assert.NotEmpty(services[0]);
        Assert.NotEmpty(background[0]);
        Assert.Equal(services[0], services[1]);
        Assert.Equal(background[0], background[1]);
        Assert.Equal(timeouts[0], timeouts[1]);
    }

    /// <summary>
    /// Аргументы compose у C#-бутстрапа и у скриптов совпадают.
    /// </summary>
    /// <remarks>
    /// F5 не может позвать скрипт: профиль запускает приложение, а не bash, поэтому
    /// бутстрап собирает аргументы сам, и знание «какие флаги и файлы нужны»
    /// оказывается в двух местах. Разойдясь, они дали бы стенд, поднятый без
    /// dev-оверрайда, — и это выглядело бы как «через скрипт работает, через F5
    /// нет».
    /// <para>
    /// Значение берётся не из текста скрипта, а вызовом его сборщика аргументов:
    /// текстовый разбор прошёл бы и на вызове, который передаёт не тот режим, —
    /// ровно так unix-стек годами поднимал production по флагу <c>--dev</c>.
    /// </para>
    /// </remarks>
    [Fact]
    public void Аргументы_compose_в_C_совпадают_со_скриптами()
    {
        var prefix = DevInfrastructureCompose
            .UpArguments(["маркер"], wait: false, waitTimeoutSeconds: 600)
            .TakeWhile(argument => argument != "up")
            .ToArray();

        var checkedPlatforms = 0;

        foreach (var platform in Platforms)
        {
            var arguments = DevComposeArguments(platform);

            if (arguments is null)
            {
                continue;
            }

            checkedPlatforms++;
            Assert.Equal(prefix, arguments);
        }

        Assert.True(
            checkedPlatforms > 0,
            "Не найден ни PowerShell, ни bash: сборщик аргументов compose не проверен."
        );
    }

    /// <summary>
    /// Флаг <c>--dev</c>/<c>-Dev</c> на обеих платформах выбирает dev-compose и
    /// <c>.env.development</c>.
    /// </summary>
    /// <remarks>
    /// Поведенческая проверка, а не текстовая: скрипт запускается с <c>--dry-run</c>
    /// и печатает итоговую команду compose. Текстовая проверка подтверждала, что
    /// в <c>common.sh</c> строка с dev-compose есть, и не видела, что <c>stack.sh</c>
    /// передаёт в неё <c>yes</c> вместо <c>dev</c>: на Unix флаг <c>--dev</c> поднимал
    /// боевой стенд.
    /// </remarks>
    [Fact]
    public void DevФлагНаОбеихПлатформахБерётDevComposeИEnvironment()
    {
        var checkedPlatforms = 0;

        var windows = RunPowerShell(". ./scripts/windows/stack.ps1 -Action Up -Dev -DryRun");

        if (windows is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, windows.ExitCode);
            Assert.Contains(
                "compose --env-file .env.development -f docker-compose.dev.yml up",
                windows.Output,
                StringComparison.Ordinal
            );
        }

        var unix = RunBash("./scripts/unix/stack.sh --action up --dev --dry-run");

        if (unix is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, unix.ExitCode);
            Assert.Contains(
                "compose --env-file .env.development -f docker-compose.dev.yml up",
                unix.Output,
                StringComparison.Ordinal
            );
        }

        Assert.True(
            checkedPlatforms > 0,
            "Не найден ни PowerShell, ни bash: вызов сборщика аргументов из stack не проверен."
        );
    }

    /// <summary>
    /// <c>deploy</c> без тега завершается ошибкой на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Раньше оба скрипта читали тег из <c>deploy/release.env.template</c>, где был
    /// зашит <c>v0.0.1</c>: пустой <c>deploy</c> молча поднимал старый релиз.
    /// Проверяется именно отказ, а не текст справки.
    /// </remarks>
    [Fact]
    public void DeployБезТегаЗавершаетсяОшибкойНаОбеихПлатформах()
    {
        var checkedPlatforms = 0;
        var message = "Не задан тег";

        var windows = RunPowerShell(". ./scripts/windows/deploy.ps1", clearImageTag: true);

        if (windows is not null)
        {
            checkedPlatforms++;
            Assert.NotEqual(0, windows.ExitCode);
            Assert.Contains(message, windows.Error + windows.Output, StringComparison.Ordinal);
        }

        var unix = RunBash("./scripts/unix/deploy.sh", clearImageTag: true);

        if (unix is not null)
        {
            checkedPlatforms++;
            Assert.NotEqual(0, unix.ExitCode);
            Assert.Contains(message, unix.Error + unix.Output, StringComparison.Ordinal);
        }

        Assert.True(
            checkedPlatforms > 0,
            "Не найден ни PowerShell, ни bash: отказ deploy без тега не проверен."
        );
    }

    /// <summary>
    /// <c>deploy</c> поднимает стенд волнами: инфраструктура отдельно и первой,
    /// приложение — порциями по 4, а не одним <c>up</c> по всем сервисам.
    /// </summary>
    /// <remarks>
    /// Одновременный старт всех сервисов перегружает встроенный DNS Docker
    /// (127.0.0.11), тот на свежесозданной сети отдаёт EAI_AGAIN, и мигратор
    /// падает с «Resource temporarily unavailable». Проверяется именно план волн:
    /// <c>MARS_COMPOSE_SERVICES</c> подменяет список сервисов (Docker не нужен),
    /// <c>MARS_COMPOSE_DRY_RUN=1</c> печатает команды вместо запуска.
    /// </remarks>
    [Fact]
    public void DeployПоднимаетСтендВолнамиНаОбеихПлатформах()
    {
        const string services =
            "postgres rabbitmq tempo prometheus grafana loki alloy "
            + "gateway client-ui alpha beta gamma delta";
        var checkedPlatforms = 0;

        var windows = RunPowerShell(
            "$env:MARS_COMPOSE_DRY_RUN='1'; "
                + $"$env:MARS_COMPOSE_SERVICES='{services}'; "
                + ". ./scripts/windows/common.ps1; "
                + "$compose = @('compose') + (Get-MarsComposeArgument -Mode Release); "
                + "Invoke-MarsComposeUpInWaves -ComposeArgument $compose -WaitTimeout 5"
        );

        if (windows is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, windows.ExitCode);
            AssertWaves(windows.Output);
        }

        var unix = RunBash(
            $"export MARS_COMPOSE_DRY_RUN=1; export MARS_COMPOSE_SERVICES='{services}'; "
                + ". ./scripts/unix/common.sh; compose_up_in_waves release 5"
        );

        if (unix is not null)
        {
            checkedPlatforms++;
            Assert.Equal(0, unix.ExitCode);
            AssertWaves(unix.Output);
        }

        Assert.True(
            checkedPlatforms > 0,
            "Не найден ни PowerShell, ни bash: план волн deploy не проверен."
        );
    }

    /// <summary>
    /// <c>deploy</c> при <c>Up</c> качает только отсутствующие образы
    /// (<c>--policy missing</c>), явный <c>Pull</c> обновляет из реестра
    /// (<c>--policy always</c>); <c>stack Pull</c> тоже пропускает локальные.
    /// </summary>
    /// <remarks>
    /// У <c>docker compose pull</c> политика по умолчанию <c>always</c>: без
    /// явной политики каждый <c>up</c> заново проверял все теги в GHCR, хотя
    /// локальные digest уже совпадали. Проверяется поведение (dry-run и
    /// поддельный docker), а не текст исходников.
    /// </remarks>
    [Fact]
    public void PullПолитикаРазличаетUpИЯвныйPull()
    {
        var stackWindows = RunPowerShell(". ./scripts/windows/stack.ps1 -Action Pull -DryRun");
        if (stackWindows is not null)
        {
            Assert.Equal(0, stackWindows.ExitCode);
            Assert.Contains("pull --policy missing", stackWindows.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("--policy always", stackWindows.Output, StringComparison.Ordinal);
        }

        var stackUnix = RunBash("./scripts/unix/stack.sh --action pull --dry-run");
        if (stackUnix is not null)
        {
            Assert.Equal(0, stackUnix.ExitCode);
            Assert.Contains("pull --policy missing", stackUnix.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("--policy always", stackUnix.Output, StringComparison.Ordinal);
        }

        var directory = Path.Combine(
            RepositoryRoot,
            "TestResults",
            "fake-pull-" + Guid.NewGuid().ToString("N")
        );
        var fakeBin = Path.Combine(directory, "bin");
        var logPath = Path.Combine(directory, "docker-args.log");
        Directory.CreateDirectory(fakeBin);

        try
        {
            WriteFakeDockerLogger(fakeBin, logPath);
            var checkedPlatforms = 0;

            var windowsUp = RunDeployPowerShellWithFakeDocker("Up", fakeBin);
            if (windowsUp is not null)
            {
                checkedPlatforms++;
                Assert.Equal(0, windowsUp.ExitCode);
                var upLines = File.ReadAllLines(logPath);
                Assert.Contains(
                    upLines,
                    line =>
                        line.Contains(" pull ", StringComparison.Ordinal)
                        && line.Contains("--policy missing", StringComparison.Ordinal)
                );
                Assert.Contains(
                    upLines,
                    line =>
                        line.Contains(" up -d ", StringComparison.Ordinal)
                        && line.Contains("--wait-timeout 1800", StringComparison.Ordinal)
                );
                Assert.DoesNotContain(
                    upLines,
                    line => line.Contains("--policy always", StringComparison.Ordinal)
                );

                File.Delete(logPath);
                var windowsPull = RunDeployPowerShellWithFakeDocker("Pull", fakeBin);
                Assert.NotNull(windowsPull);
                Assert.Equal(0, windowsPull!.ExitCode);
                var pullLines = File.ReadAllLines(logPath);
                Assert.Contains(
                    pullLines,
                    line =>
                        line.Contains(" pull ", StringComparison.Ordinal)
                        && line.Contains("--policy always", StringComparison.Ordinal)
                );
            }

            if (!OperatingSystem.IsWindows())
            {
                var unixUp = RunDeployBashWithFakeDocker("up", fakeBin);
                if (unixUp is not null)
                {
                    checkedPlatforms++;
                    Assert.Equal(0, unixUp.ExitCode);
                    var upLines = File.ReadAllLines(logPath);
                    Assert.Contains(
                        upLines,
                        line =>
                            line.Contains(" pull ", StringComparison.Ordinal)
                            && line.Contains("--policy missing", StringComparison.Ordinal)
                    );
                    Assert.Contains(
                        upLines,
                        line =>
                            line.Contains(" up -d ", StringComparison.Ordinal)
                            && line.Contains("--wait-timeout 1800", StringComparison.Ordinal)
                    );

                    File.Delete(logPath);
                    var unixPull = RunDeployBashWithFakeDocker("pull", fakeBin);
                    Assert.NotNull(unixPull);
                    Assert.Equal(0, unixPull!.ExitCode);
                    var pullLines = File.ReadAllLines(logPath);
                    Assert.Contains(
                        pullLines,
                        line =>
                            line.Contains(" pull ", StringComparison.Ordinal)
                            && line.Contains("--policy always", StringComparison.Ordinal)
                    );
                }
            }

            Assert.True(
                checkedPlatforms > 0,
                "Не найден ни PowerShell, ни bash: политика pull deploy не проверена."
            );
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Healthcheck postgres переживает полный fsync каталога данных после
    /// прерванной остановки PG18, а healthcheck tempo — долгий первый опрос
    /// blocklist (30k блоков — минуты); штатная остановка postgres получает
    /// время на чистое завершение.
    /// </summary>
    [Fact]
    public void PostgresИTempoHealthcheckТерпятДолгийСтарт()
    {
        var compose = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.yml")
        );
        var start = compose.IndexOf("  postgres:", StringComparison.Ordinal);
        var end = compose.IndexOf("  db-init:", StringComparison.Ordinal);

        Assert.True(start >= 0 && end > start, "В docker-compose.yml не найден блок postgres.");

        var block = compose[start..end];

        Assert.Contains("stop_grace_period: 60s", block, StringComparison.Ordinal);
        Assert.Contains("start_period: 300s", block, StringComparison.Ordinal);
        Assert.Contains("interval: 10s", block, StringComparison.Ordinal);
        Assert.Contains("retries: 90", block, StringComparison.Ordinal);

        var tempoStart = compose.IndexOf("  tempo:", StringComparison.Ordinal);
        var tempoEnd = compose.IndexOf("  prometheus:", tempoStart);

        Assert.True(
            tempoStart >= 0 && tempoEnd > tempoStart,
            "В docker-compose.yml не найден блок tempo."
        );
        Assert.Contains(
            "start_period: 480s",
            compose[tempoStart..tempoEnd],
            StringComparison.Ordinal
        );
    }

    /// <summary>
    /// Пишет поддельный <c>docker</c>, который только записывает аргументы в лог.
    /// </summary>
    private static void WriteFakeDockerLogger(string fakeBin, string logPath)
    {
        if (OperatingSystem.IsWindows())
        {
            var batch = Path.Combine(fakeBin, "docker.cmd");
            File.WriteAllText(batch, $"@echo off\r\necho %*>>\"{logPath}\"\r\nexit /b 0\r\n");
            return;
        }

        var script = Path.Combine(fakeBin, "docker");
        File.WriteAllText(
            script,
            $"#!/bin/sh\nprintf '%s\\n' \"$*\" >> {QuotePosix(logPath)}\nexit 0\n"
        );
        File.SetUnixFileMode(
            script,
            UnixFileMode.UserRead
                | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead
                | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead
                | UnixFileMode.OtherExecute
        );
    }

    /// <summary>Запускает <c>deploy.ps1</c> с поддельным docker в PATH.</summary>
    private static ProcessResult? RunDeployPowerShellWithFakeDocker(
        string action,
        string fakeBin
    ) =>
        RunPowerShell(
            "$env:PATH = "
                + QuotePowerShell(fakeBin + (OperatingSystem.IsWindows() ? ";" : ":"))
                + " + $env:PATH; "
                + "$env:MARS_COMPOSE_SERVICES = 'postgres gateway'; "
                + "$env:MARS_IMAGE_TAG = 'v1.10.0'; "
                + $". ./scripts/windows/deploy.ps1 -Action {action} -Tag v1.10.0"
        );

    /// <summary>Запускает <c>deploy.sh</c> с поддельным docker в PATH.</summary>
    private static ProcessResult? RunDeployBashWithFakeDocker(string action, string fakeBin) =>
        RunBash(
            "set -euo pipefail\n"
                + $"export PATH={QuotePosix(fakeBin)}:\"$PATH\"\n"
                + "export MARS_COMPOSE_SERVICES='postgres gateway'\n"
                + "export MARS_IMAGE_TAG='v1.10.0'\n"
                + $"./scripts/unix/deploy.sh --action {action} --tag v1.10.0\n"
        );

    /// <summary>
    /// Роли, базы и пароли сервисов приводит к окружению сервис <c>db-init</c>,
    /// а не отдельная сверка в скриптах деплоя.
    /// </summary>
    /// <remarks>
    /// <c>01-databases.sh</c> раньше выполнялся только на пустом томе: новый
    /// сервис оставался без роли и базы, а смена <c>MARS_*_PASSWORD</c> не
    /// доходила до роли. Теперь скрипт идемпотентно создаёт недостающее и
    /// обновляет пароли, а compose запускает его через <c>db-init</c> до
    /// сервисов с БД. Дублирующая сверка в скриптах удалена: она падала на
    /// отсутствующей роли до того, как <c>db-init</c> успевал её создать.
    /// </remarks>
    [Fact]
    public void РолиИБазыПриводитСервисDbInit()
    {
        var compose = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.yml")
        );

        Assert.Contains(
            "db-init: { condition: service_completed_successfully }",
            compose,
            StringComparison.Ordinal
        );

        var script = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(
                "infrastructure",
                "db-init",
                "01-databases.sh"
            )
        );

        foreach (var fragment in new[] { "ALTER ROLE", "CREATE ROLE", "CREATE DATABASE" })
        {
            Assert.Contains(fragment, script, StringComparison.Ordinal);
        }

        foreach (
            var file in new[]
            {
                new[] { "scripts", "windows", "deploy.ps1" },
                new[] { "scripts", "windows", "common.ps1" },
                new[] { "scripts", "unix", "deploy.sh" },
                new[] { "scripts", "unix", "common.sh" },
            }
        )
        {
            var text = File.ReadAllText(ClientUiImageWorkflowTests.FindRepositoryFile(file));

            Assert.DoesNotContain("Sync-MarsDatabasePasswords", text, StringComparison.Ordinal);
            Assert.DoesNotContain("sync_database_passwords", text, StringComparison.Ordinal);
            Assert.DoesNotContain("PasswordEnvFile", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// <c>deploy</c> обрывает вторую волну на цикле перезапуска и не путает её
    /// с первой.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Инцидент: в образе не было нужной сборки, контейнер с
    /// <c>restart: unless-stopped</c> перезапускался, <c>up --wait</c> считал его
    /// неготовым все 900 секунд и падал безымянным «завершился с ошибкой» — без
    /// сервиса и без причины.
    /// </para>
    /// <para>
    /// Поддельный <c>docker</c> поднимает каждую волну фиксированно (настоящий
    /// Docker не нужен) и всё время называет <c>sound-request</c> в
    /// <c>restarting</c> с ID, отличным от снимка до волны. Сервис входит только
    /// во вторую волну, поэтому прогон доказывает три вещи сразу: обрыв
    /// срабатывает, относится именно ко второй волне и не валит первую.
    /// Пауза у обеих волн: первая должна успеть опросить <c>ps</c>, иначе
    /// «сервис перезапускается, но его нет в этой волне» не отыгрывается.
    /// Таймаут 60 секунд и предел в 25 секунд показывают, что его не дожидались.
    /// </para>
    /// </remarks>
    [Fact]
    public void DeployОбрываетВторуюВолнуНаЦиклеПерезапуска()
    {
        var runs = RunFakeDeploy(
            "postgres rabbitmq gateway sound-request",
            new FakeDockerBehaviour(
                "sound-request",
                "old000000001",
                "new000000002",
                "restarting",
                0,
                8
            )
        );

        foreach (var (platform, result, elapsed) in runs.Results())
        {
            AssertAbortOnWave(platform, result, elapsed, "волна 2");
        }

        Assert.True(
            runs.CheckedPlatforms > 0,
            "Не найден ни PowerShell, ни bash: обрыв ожидания на цикле перезапуска не проверен."
        );
    }

    /// <summary>
    /// Старый контейнер, оставшийся в <c>restarting</c> с прошлого деплоя, не
    /// валит новую волну.
    /// </summary>
    /// <remarks>
    /// Это регрессия на ложное срабатывание: без снимка ID первый же опрос видит
    /// контейнер, который перезапускался ещё до волны, и снимает <c>up</c> раньше,
    /// чем compose успел его пересоздать. Подделка отдаёт один и тот же ID и до
    /// волны, и в опросе, поэтому волна обязана дойти до конца. Пауза нужна
    /// только волне с сервисом: инфраструктурная ничего не проверяет и не
    /// должна удлинять тест.
    /// </remarks>
    [Fact]
    public void DeployНеВалитВолнуНаСтаромПерезапущенномКонтейнере()
    {
        var runs = RunFakeDeploy(
            "postgres rabbitmq gateway sound-request",
            new FakeDockerBehaviour(
                "sound-request",
                "same00000001",
                "same00000001",
                "restarting",
                0,
                8,
                GateService: "sound-request"
            )
        );

        foreach (var (platform, result, _) in runs.Results())
        {
            var text = result.Output + result.Error;

            Assert.True(
                result.ExitCode == 0,
                $"{platform}: волна упала на старом контейнере.\n{text}"
            );
            Assert.DoesNotContain("прерван", text, StringComparison.Ordinal);
        }

        Assert.True(runs.CheckedPlatforms > 0, "Не найден ни PowerShell, ни bash.");
    }

    /// <summary>
    /// Одиночный перезапуск не валит волну: состояние должно наблюдаться два
    /// опроса подряд, а счётчик — сбрасываться.
    /// </summary>
    /// <remarks>
    /// Подделка чередует <c>restarting</c> и <c>running</c>: опросы дают
    /// <c>restarting → running → restarting → running</c> (на Windows те же
    /// четыре опроса укладываются в паузу с запасом; минимум три перехода
    /// гарантирован и там). Правильная реализация обнуляет счётчик на
    /// <c>running</c> и дожидается конца волны; реализация, которая рвёт
    /// ожидание на первом же <c>restarting</c>, падает на первом опросе, а
    /// которая копит счётчик без сброса — на третьем.
    /// </remarks>
    [Fact]
    public void DeployНеВалитВолнуНаОдиночномПерезапуске()
    {
        var runs = RunFakeDeploy(
            "postgres rabbitmq gateway sound-request",
            new FakeDockerBehaviour(
                "sound-request",
                "old000000001",
                "new000000002",
                "restarting",
                0,
                12,
                Flapping: true,
                GateService: "sound-request"
            )
        );

        foreach (var (platform, result, _) in runs.Results())
        {
            var text = result.Output + result.Error;

            Assert.True(
                result.ExitCode == 0,
                $"{platform}: одиночный перезапуск снял ожидание волны.\n{text}"
            );
            Assert.DoesNotContain("прерван", text, StringComparison.Ordinal);
        }

        Assert.True(runs.CheckedPlatforms > 0, "Не найден ни PowerShell, ни bash.");
    }

    /// <summary>
    /// Ненулевой код <c>up</c> называется вместе с сервисами волны и подсказкой
    /// про логи, а не безымянным «завершился с ошибкой».
    /// </summary>
    /// <remarks>
    /// Ветка не покрывалась: раньше падение волны без цикла перезапуска
    /// (например, <c>is unhealthy</c> от самого compose) давало сообщение без
    /// имён сервисов, и причина оставалась неизвестной.
    /// </remarks>
    [Fact]
    public void DeployНазываетСервисыИКодПриОшибкеВолны()
    {
        var runs = RunFakeDeploy(
            "postgres rabbitmq gateway",
            new FakeDockerBehaviour(
                "gateway",
                "old000000001",
                "new000000002",
                "exited",
                3,
                0,
                GateService: "gateway"
            )
        );

        foreach (var (platform, result, _) in runs.Results())
        {
            var text = result.Output + result.Error;

            Assert.NotEqual(0, result.ExitCode);
            Assert.Contains("gateway", text, StringComparison.Ordinal);
            Assert.Contains("код 3", text, StringComparison.Ordinal);

            // Состояние контейнера — общее у обеих платформ: без него сообщение
            // снова станет безымянным для того, кто читает лог впервые.
            Assert.Contains("gateway=exited", text, StringComparison.Ordinal);
            Assert.Contains("logs", text, StringComparison.Ordinal);
        }

        Assert.True(runs.CheckedPlatforms > 0, "Не найден ни PowerShell, ни bash.");
    }

    /// <summary>
    /// Что поддельный <c>docker</c> отвечает на <c>ps</c> и как долго «поднимает»
    /// волну.
    /// </summary>
    /// <param name="Service">Сервис, который подделка называет всегда.</param>
    /// <param name="BaselineId">ID в ответе на снимок до волны (<c>{{.ID}}</c>).</param>
    /// <param name="CurrentId">ID в ответе на опрос (<c>{{.ID}}={{.State}}</c>).</param>
    /// <param name="State">Состояние в опросе.</param>
    /// <param name="UpExitCode">Код, с которым завершается <c>up</c>.</param>
    /// <param name="UpPauseTicks">
    /// Сколько «тиков» длится <c>up</c>. Тик — не секунда: POSIX-подделка спит
    /// по тику в секунду (<c>exec sleep</c>), Windows крутит счётный цикл из
    /// 3 млн итераций на тик. На быстрой машине тик выходит ≈0.7 с, поэтому
    /// запас до нужного опроса остаётся не меньше двукратного; на медленной
    /// пауза только длиннее, и тест не торопится.
    /// </param>
    /// <param name="Flapping">
    /// Чередовать <c>restarting</c> и <c>running</c>: на первом опросе
    /// <c>restarting</c>, на втором <c>running</c> и так далее.
    /// </param>
    /// <param name="GateService">
    /// Если задан, <c>up</c> реагирует (пауза и <paramref name="UpExitCode"/>)
    /// только в волне с этим сервисом, а прочие волны завершаются сразу
    /// успешно. Так проверка сброса счётчика и ошибки волны не платит за
    /// инфраструктурную волну; без гейта (проверка изоляции волн) пауза есть у
    /// всех волн, иначе первая не успела бы опросить <c>ps</c>.
    /// </param>
    private sealed record FakeDockerBehaviour(
        string Service,
        string BaselineId,
        string CurrentId,
        string State,
        int UpExitCode,
        int UpPauseTicks,
        bool Flapping = false,
        string? GateService = null
    );

    /// <summary>
    /// Прогон волнового старта на подделке: результаты по доступным платформам.
    /// </summary>
    private sealed record FakeDeployRun(
        ProcessResult? PowerShell,
        TimeSpan PowerShellElapsed,
        ProcessResult? Bash,
        TimeSpan BashElapsed
    )
    {
        public int CheckedPlatforms => (PowerShell is null ? 0 : 1) + (Bash is null ? 0 : 1);

        public IEnumerable<(string Platform, ProcessResult Result, TimeSpan Elapsed)> Results()
        {
            if (PowerShell is not null)
            {
                yield return ("PowerShell", PowerShell, PowerShellElapsed);
            }

            if (Bash is not null)
            {
                yield return ("bash", Bash, BashElapsed);
            }
        }
    }

    /// <summary>
    /// Готовит подделку во временном каталоге и прогоняет волновой старт.
    /// </summary>
    /// <remarks>
    /// Каталог внутри репозитория, а не в системном temp: bash под Windows может
    /// оказаться WSL, где путь другого диска не резолвится.
    /// </remarks>
    private static FakeDeployRun RunFakeDeploy(string services, FakeDockerBehaviour behaviour)
    {
        var directory = Path.Combine(
            RepositoryRoot,
            "TestResults",
            "fake-deploy-" + Guid.NewGuid().ToString("N")
        );
        var fakeBin = Path.Combine(directory, "bin");
        Directory.CreateDirectory(fakeBin);

        try
        {
            WriteFakeDocker(fakeBin, behaviour);

            var powershell = RunMeasured(
                () => RunWavesPowerShell(fakeBin, services),
                out var powershellElapsed
            );
            ProcessResult? bash = null;
            var bashElapsed = TimeSpan.Zero;

            // bash-ветка только на не-Windows: там же и POSIX-подделка.
            if (!OperatingSystem.IsWindows())
            {
                bash = RunMeasured(() => RunWavesBash(fakeBin, services), out bashElapsed);
            }

            return new FakeDeployRun(powershell, powershellElapsed, bash, bashElapsed);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Волновой старт Windows-скрипта с поддельным docker в PATH.</summary>
    /// <remarks>
    /// Исключение ловится здесь, а не отдаётся хосту: на Linux pwsh рисует
    /// ошибку «представлением» шириной в консоль, рвёт сообщение на строки с
    /// префиксом <c>|</c> и вставляет перевод строки внутрь фразы («код» /
    /// «| 3»). Тогда проверки по подстроке зависят от ширины терминала, а не
    /// от текста скрипта. Сообщение печатается как есть — ровно так, как его
    /// печатает bash-плечо.
    /// </remarks>
    private static ProcessResult? RunWavesPowerShell(string fakeBin, string services) =>
        RunPowerShell(
            "$env:PATH = "
                + QuotePowerShell(fakeBin + (OperatingSystem.IsWindows() ? ";" : ":"))
                + " + $env:PATH; "
                + "Remove-Item Env:MARS_COMPOSE_DRY_RUN -ErrorAction SilentlyContinue; "
                + $"$env:MARS_COMPOSE_SERVICES = '{services}'; "
                + "try { . ./scripts/windows/common.ps1; "
                + "Invoke-MarsComposeUpInWaves -ComposeArgument @('compose') -WaitTimeout 60 } "
                + "catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }"
        );

    /// <summary>Волновой старт unix-скрипта с поддельным docker в PATH.</summary>
    private static ProcessResult? RunWavesBash(string fakeBin, string services) =>
        RunBash(
            "set -u\n"
                + $"export PATH={QuotePosix(fakeBin)}:\"$PATH\"\n"
                + "unset MARS_COMPOSE_DRY_RUN\n"
                + $"export MARS_COMPOSE_SERVICES='{services}'\n"
                + "set -euo pipefail\n"
                + ". ./scripts/unix/common.sh\n"
                + "compose_up_in_waves release 60\n"
        );

    /// <summary>Пишет подделку под текущую платформу и делает её исполняемой.</summary>
    private static void WriteFakeDocker(string fakeBin, FakeDockerBehaviour behaviour)
    {
        var marker = Path.Combine(fakeBin, "flap.state");

        if (OperatingSystem.IsWindows())
        {
            var batch = Path.Combine(fakeBin, "docker.cmd");
            File.WriteAllText(batch, FakeDockerBatch(behaviour, marker).ReplaceLineEndings("\r\n"));
            return;
        }

        var script = Path.Combine(fakeBin, "docker");
        File.WriteAllText(script, FakeDockerPosix(behaviour, marker).ReplaceLineEndings("\n"));
        File.SetUnixFileMode(
            script,
            UnixFileMode.UserRead
                | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead
                | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead
                | UnixFileMode.OtherExecute
        );
    }

    /// <summary>
    /// Поддельный <c>docker</c> для Windows.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Пауза — счётный цикл, а не <c>ping</c>/<c>timeout</c>: дочерний процесс
    /// унаследовал бы канал вывода и держал бы его открытым после убийства
    /// подделки, а тест ждал бы EOF, которого нет.
    /// </para>
    /// <para>
    /// Формат <c>ps</c> распознаётся по подстрокам <c>.ID</c>/<c>.State</c> в
    /// аргументах, поэтому подделка отвечает на то, что скрипт действительно
    /// спросил, а не на заученную строку. На любой <c>ps</c> без <c>-a</c>
    /// подделка отвечает пусто, как настоящий compose: без <c>-a</c> он не
    /// показывает перезапускающийся контейнер.
    /// </para>
    /// </remarks>
    private static string FakeDockerBatch(FakeDockerBehaviour behaviour, string marker)
    {
        var poll = behaviour.Flapping
            ? $"""
                if exist "{marker}" (
                  del "{marker}"
                  echo {behaviour.Service}={behaviour.CurrentId}=running
                ) else (
                  >"{marker}" echo x
                  echo {behaviour.Service}={behaviour.CurrentId}=restarting
                )
                """
            : $"echo {behaviour.Service}={behaviour.CurrentId}={behaviour.State}";

        var pause =
            behaviour.UpPauseTicks > 0
                ? $"for /l %%i in (1,1,{behaviour.UpPauseTicks * 3000000}) do rem"
                : "rem";

        var scan = behaviour.GateService is null
            ? string.Empty
            : $"if \"%%~a\"==\"{behaviour.GateService}\" set \"target=1\"";

        var upBody = behaviour.GateService is null
            ? string.Empty
            : "if not \"%target%\"==\"1\" exit /b 0";

        return $"""
            @echo off
            setlocal
            set "mode="
            set "all="
            set "status="
            set "restarting="
            set "target="
            for %%a in (%*) do (
              if "%%~a"=="up" set "mode=up"
              if "%%~a"=="ps" set "mode=ps"
              if "%%~a"=="logs" set "mode=logs"
              if "%%~a"=="-a" set "all=1"
              if "%%~a"=="--status" set "status=1"
              if "%%~a"=="restarting" set "restarting=1"
              {scan}
            )
            set "raw=%*"
            set "withoutstate=%raw:.State=%"
            set "withoutid=%raw:.ID=%"
            set "hasstate="
            set "hasid="
            if not "%withoutstate%"=="%raw%" set "hasstate=1"
            if not "%withoutid%"=="%raw%" set "hasid=1"
            if "%mode%"=="ps" (
              if not "%all%"=="1" exit /b 0
              if "%all%%status%%restarting%"=="111" echo {behaviour.Service}
              if not defined status (
                if defined hasstate if not defined hasid echo {behaviour.Service}={behaviour.State}
                if defined hasid if defined hasstate call :poll
                if defined hasid if not defined hasstate call :baseline
              )
              exit /b 0
            )
            if "%mode%"=="up" goto :upgo
            if "%mode%"=="logs" (
              echo CRASHLOG-MARKER: service exited with code 139
              exit /b 0
            )
            exit /b 0

            :baseline
            echo {behaviour.Service}={behaviour.BaselineId}
            goto :eof

            :poll
            {poll}
            goto :eof

            :upgo
            {upBody}
            {pause}
            exit /b {behaviour.UpExitCode}

            """;
    }

    /// <summary>
    /// Поддельный <c>docker</c> для unix: то же поведение, пауза — <c>sleep</c>
    /// через <c>exec</c>, чтобы <c>kill</c> снимал именно ожидающий процесс.
    /// </summary>
    private static string FakeDockerPosix(FakeDockerBehaviour behaviour, string marker)
    {
        var poll = behaviour.Flapping
            ? $"""
                if [ -f "{marker}" ]; then
                    rm -f "{marker}"
                    echo "{behaviour.Service}={behaviour.CurrentId}=running"
                else
                    : > "{marker}"
                    echo "{behaviour.Service}={behaviour.CurrentId}=restarting"
                fi
                """
            : $"echo \"{behaviour.Service}={behaviour.CurrentId}={behaviour.State}\"";

        var scan = behaviour.GateService is null
            ? ":"
            : $"""
                if [ "$arg" = "{behaviour.GateService}" ]; then
                    target="1"
                fi
                """;

        // exec: убийство ожидателя не оставляет сироту, который держал бы
        // унаследованный stdout (иначе тест ждал бы EOF до грейса TryInvoke).
        var pause =
            behaviour.UpPauseTicks == 0 ? ":"
            : behaviour.UpExitCode == 0 ? $"exec sleep {behaviour.UpPauseTicks}"
            : $"sleep {behaviour.UpPauseTicks}";

        var upBody = behaviour.GateService is null
            ? $"""
                {pause}
                exit {behaviour.UpExitCode}
                """
            : $"""
                if [ "$target" != "1" ]; then
                    exit 0
                fi
                {pause}
                exit {behaviour.UpExitCode}
                """;

        return $"""
            #!/bin/sh
            mode=""
            fmt=""
            all=""
            status=""
            restarting=""
            target=""
            previous=""
            for arg in "$@"; do
                if [ "$previous" = "--format" ]; then
                    fmt="$arg"
                fi
                case "$arg" in
                    up) mode="up" ;;
                    ps) mode="ps" ;;
                    logs) mode="logs" ;;
                    -a) all="1" ;;
                    --status) status="1" ;;
                    restarting) restarting="1" ;;
                esac
                {scan}
                previous="$arg"
            done
            if [ "$mode" = "ps" ]; then
                if [ "$all" != "1" ]; then
                    exit 0
                fi
                if [ "$all" = "1" ] && [ "$status" = "1" ] && [ "$restarting" = "1" ]; then
                    echo "{behaviour.Service}"
                fi
                case "$fmt" in
                    *".State"*)
                        case "$fmt" in
                            *".ID"*)
                                {poll}
                                ;;
                            *)
                                echo "{behaviour.Service}={behaviour.State}"
                                ;;
                        esac
                        ;;
                    *".ID"*)
                        echo "{behaviour.Service}={behaviour.BaselineId}"
                        ;;
                esac
                exit 0
            fi
            if [ "$mode" = "logs" ]; then
                echo "CRASHLOG-MARKER: container exited with code 139"
                exit 0
            fi
            if [ "$mode" = "up" ]; then
                {upBody}
            fi
            exit 0

            """;
    }

    /// <summary>
    /// Проверяет, что волна упала быстро, а сообщение об обрыве относится к
    /// нужной волне и содержит лог.
    /// </summary>
    /// <remarks>
    /// Ищется именно строка обрыва: имя сервиса встречается и в плане волны
    /// («Волна 2: gateway, sound-request»), поэтому проверка по всему выводу
    /// прошла бы и на сообщении о первой волне.
    /// </remarks>
    private static void AssertAbortOnWave(
        string platform,
        ProcessResult result,
        TimeSpan elapsed,
        string wave
    )
    {
        Assert.NotEqual(0, result.ExitCode);

        var text = result.Output + result.Error;
        var abort = text.Split('\n')
            .Select(line => line.Trim())
            .FirstOrDefault(line => line.Contains("прерван", StringComparison.Ordinal));

        Assert.False(string.IsNullOrEmpty(abort), $"{platform}: нет строки обрыва волны.\n{text}");
        Assert.Contains("прерван", abort, StringComparison.Ordinal);
        Assert.Contains(wave, abort, StringComparison.Ordinal);
        Assert.Contains("sound-request", abort, StringComparison.Ordinal);
        Assert.Contains("цикл перезапуска", abort, StringComparison.Ordinal);
        Assert.DoesNotContain("инфраструктура", abort, StringComparison.Ordinal);

        // Первая волна отработала: её план напечатан, обрыв — у второй.
        Assert.Contains("Волна 1", text, StringComparison.Ordinal);
        Assert.Contains("Волна 2", text, StringComparison.Ordinal);
        Assert.Contains("CRASHLOG-MARKER", text, StringComparison.Ordinal);

        Assert.True(
            elapsed < TimeSpan.FromSeconds(25),
            $"{platform}: ожидание волны не прервано за {elapsed.TotalSeconds:0.0} с"
                + " при таймауте готовности 60 с."
        );
    }

    /// <summary>
    /// Сборка dev-стенда — отдельные строки по одному сервису, а <c>up</c> без
    /// <c>--build</c>.
    /// </summary>
    private static void AssertDevBuildStep(string output)
    {
        var lines = output.Split(
            ['\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        var builds = lines
            .Where(line => line.Contains(" build ", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(2, builds.Count);

        // Последнее слово команды — имя сервиса: `--build-arg` из
        // MARS_BUILD_PROXY_URL встаёт между `build` и сервисом, поэтому
        // EndsWith по всей строке зависел от переменной окружения.
        Assert.Contains(builds, line => LastWord(line) == "client-ui");
        Assert.Contains(builds, line => LastWord(line) == "gateway");

        // Оба сервиса в одной команде — это снова bake со всеми его дедлайнами.
        Assert.DoesNotContain(
            builds,
            line =>
            {
                var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                return words.Length >= 2
                    && words[^2] is "client-ui" or "gateway"
                    && words[^1] is "client-ui" or "gateway";
            }
        );

        var up = lines.Single(line => line.Contains(" up -d ", StringComparison.Ordinal));

        Assert.Contains("--remove-orphans", up, StringComparison.Ordinal);
        Assert.DoesNotContain("--build", up, StringComparison.Ordinal);

        static string LastWord(string line) =>
            line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1];
    }

    private static void AssertWaves(string output)
    {
        var waves = output
            .Split(
                ['\r', '\n'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .Where(line => line.Contains(" up -d --wait", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(3, waves.Count);

        // Первая волна — только инфраструктура, и именно она снимает orphans.
        Assert.Contains("--remove-orphans", waves[0], StringComparison.Ordinal);
        Assert.Contains("postgres", waves[0], StringComparison.Ordinal);
        Assert.Contains("rabbitmq", waves[0], StringComparison.Ordinal);
        Assert.DoesNotContain("gateway", waves[0], StringComparison.Ordinal);

        // Приложение — порциями по 4: сначала первые четыре, затем последние два.
        foreach (var service in new[] { "gateway", "client-ui", "alpha", "beta" })
        {
            Assert.Contains(service, waves[1], StringComparison.Ordinal);
        }

        Assert.DoesNotContain("--remove-orphans", waves[1], StringComparison.Ordinal);
        Assert.DoesNotContain("gamma", waves[1], StringComparison.Ordinal);

        foreach (var service in new[] { "gamma", "delta" })
        {
            Assert.Contains(service, waves[2], StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Владелец из origin приводит к нижнему регистру и не путает репозиторий с
    /// владельцем на обеих платформах.
    /// </summary>
    /// <remarks>
    /// Unix-версия когда-то вырезала последний сегмент URL жадным <c>.*/</c> и
    /// получала имя репозитория (<c>MARS</c>) вместо владельца, да ещё и в верхнем
    /// регистре: <c>deploy</c> тянул образы из <c>ghcr.io/mars</c>.
    /// </remarks>
    [Theory]
    [InlineData("https://github.com/RXDCODX/MARS.git", "rxdcodx")]
    [InlineData("git@github.com:RXDCODX/MARS.git", "rxdcodx")]
    public void ВладелецИзOriginВНижнемРегистре(string url, string expected)
    {
        // Каталог внутри репозитория, а не системный temp: bash под Windows может
        // оказаться WSL, где путь другого диска не резолвится, а относительный
        // путь от рабочего каталога работает везде. TestResults уже в .gitignore.
        var directory = Path.Combine(
            RepositoryRoot,
            "TestResults",
            "owner-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(directory);

        try
        {
            Assert.Equal(0, RunGit(directory, "init", "-q").ExitCode);
            Assert.Equal(0, RunGit(directory, "remote", "add", "origin", url).ExitCode);

            var checkedPlatforms = 0;

            var windows = RunPowerShell(
                ". ../../scripts/windows/common.ps1; Get-MarsGitRemote",
                workingDirectory: directory
            );

            if (windows is not null)
            {
                checkedPlatforms++;
                Assert.Equal(expected, windows.Output.Trim());
            }

            var unix = RunBash(
                ". ../../scripts/unix/common.sh; git_owner",
                workingDirectory: directory
            );

            if (unix is not null)
            {
                checkedPlatforms++;
                Assert.Equal(expected, unix.Output.Trim());
            }

            Assert.True(
                checkedPlatforms > 0,
                "Не найден ни PowerShell, ни bash: git_owner не проверен."
            );
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Аргументы dev-стенда, напечатанные сборщиком платформы, вместе с <c>compose</c>.
    /// </summary>
    private static List<string>? DevComposeArguments(string platform)
    {
        var result =
            platform == "windows"
                ? RunPowerShell(
                    ". ./scripts/windows/common.ps1; Write-Output ((Get-MarsComposeArgument -Mode Dev) -join ' ')"
                )
                : RunBash(". ./scripts/unix/common.sh; compose_args dev");

        if (result is null || result.ExitCode != 0)
        {
            return null;
        }

        return
        [
            "compose",
            .. result.Output.Split(
                [' ', '\t', '\r', '\n'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            ),
        ];
    }

    /// <summary>
    /// Запускает проверку скрипта и замеряет, сколько она заняла.
    /// </summary>
    /// <remarks>
    /// Время запуска — часть контракта: зависание на таймауте готовности и есть
    /// инцидент, ради которого появился опрос цикла перезапуска.
    /// </remarks>
    private static ProcessResult? RunMeasured(Func<ProcessResult?> run, out TimeSpan elapsed)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var result = run();
        elapsed = stopwatch.Elapsed;

        return result;
    }

    /// <summary>Результат запуска внешней программы.</summary>
    private sealed record ProcessResult(int ExitCode, string Output, string Error);

    /// <summary>Интерпретатор Python: команда и её префикс (<c>py -3</c>).</summary>
    private sealed record PythonInterpreter(string Executable, IReadOnlyList<string> Prefix);

    /// <summary>Запускает PowerShell на платформе, если он есть.</summary>
    private static ProcessResult? RunPowerShell(
        string command,
        string? workingDirectory = null,
        bool clearImageTag = false
    )
    {
        foreach (var executable in new[] { "pwsh", "powershell" })
        {
            var result = TryInvoke(
                executable,
                ["-NoProfile", "-NonInteractive", "-Command", command],
                workingDirectory ?? RepositoryRoot,
                clearImageTag
            );

            if (result is not null)
            {
                return result;
            }
        }

        return null;
    }

    /// <summary>Запускает bash на платформе, если он есть.</summary>
    private static ProcessResult? RunBash(
        string script,
        string? workingDirectory = null,
        bool clearImageTag = false,
        bool nonInteractiveEnvironment = true
    ) =>
        TryInvoke(
            "bash",
            ["-c", script],
            workingDirectory ?? RepositoryRoot,
            clearImageTag,
            nonInteractiveEnvironment
        );

    /// <summary>Запускает git в каталоге.</summary>
    private static ProcessResult RunGit(string directory, params string[] arguments) =>
        TryInvoke("git", arguments, directory, clearImageTag: false)
        ?? throw new InvalidOperationException("git не найден в PATH.");

    /// <summary>Запускает Python-скрипт репозитория с закрытым stdin.</summary>
    private static ProcessResult RunPython(
        PythonInterpreter python,
        IReadOnlyList<string> arguments,
        bool nonInteractiveEnvironment = true
    ) =>
        TryInvoke(
            python.Executable,
            [.. python.Prefix, .. arguments],
            RepositoryRoot,
            clearImageTag: false,
            nonInteractiveEnvironment: nonInteractiveEnvironment
        )
        ?? throw new InvalidOperationException(
            $"{python.Executable} исчез после проверки --version."
        );

    /// <summary>Python в PATH: <c>python</c>, затем <c>python3</c>, затем <c>py -3</c>.</summary>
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
            var probe = TryInvoke(
                candidate.Executable,
                [.. candidate.Prefix, "--version"],
                RepositoryRoot,
                clearImageTag: false
            );

            // Псевдоним-заглушка Microsoft Store запускается и выходит с 9009:
            // команда «есть», а Python за ней нет.
            if (probe is { ExitCode: 0 })
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Предел ожидания дочернего процесса: зависание — ошибка, а не стопор прогона.</summary>
    private static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(120);

    /// <summary>Запуск процесса; <c>null</c>, если исполняемого файла нет.</summary>
    /// <remarks>
    /// stdin закрывается сразу, а в окружение добавляется
    /// <c>MARS_NONINTERACTIVE=1</c>: на терминале разработчика скрипт иначе
    /// спросил бы тег или действие и ждал ввода, а тест висел бы вместо падения.
    /// Чтение stdout и stderr идёт одновременно, поэтому заполненный буфер
    /// одного потока не блокирует другой.
    /// </remarks>
    private static ProcessResult? TryInvoke(
        string executable,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        bool clearImageTag,
        bool nonInteractiveEnvironment = true
    )
    {
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo(executable)
            {
                WorkingDirectory = workingDirectory,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            foreach (var argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }

            info.Environment["NO_COLOR"] = "1";

            if (nonInteractiveEnvironment)
            {
                info.Environment["MARS_NONINTERACTIVE"] = "1";
            }
            else
            {
                // Поведение без переменной проверяется отдельным тестом: значение
                // не должно протечь из окружения тестового процесса.
                info.Environment.Remove("MARS_NONINTERACTIVE");
            }

            if (clearImageTag)
            {
                info.Environment.Remove("MARS_IMAGE_TAG");
            }

            using var process = System.Diagnostics.Process.Start(info)!;

            // Закрытый stdin — второй рубеж после MARS_NONINTERACTIVE: чтение из
            // него немедленно даёт EOF, а не ждёт клавиши. Процесс мог уже
            // завершиться, и закрытие его канала — не ошибка сценария.
            try
            {
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // Канал уже закрыт вместе с процессом.
            }

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit((int)ProcessTimeout.TotalMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5_000);
                throw new TimeoutException(
                    $"{executable} не завершился за {ProcessTimeout.TotalSeconds:0} с."
                );
            }

            // Процесс мог выйти, оставив канал открытым у потомка: ждать EOF
            // бесконечно нельзя, иначе таймаут процесса не спасает от зависшего
            // прогона.
            if (!Task.WaitAll([outputTask, errorTask], TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException($"{executable} не закрыл потоки вывода за 10 с.");
            }

            return new ProcessResult(
                process.ExitCode,
                outputTask.GetAwaiter().GetResult(),
                errorTask.GetAwaiter().GetResult()
            );
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    /// <summary>Разбор списка служб: кавычки PowerShell и разделители пробелом.</summary>
    private static List<string> SplitList(string value) =>
        value
            .Replace("\"", string.Empty, StringComparison.Ordinal)
            .Split(
                [',', ' ', '\t'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .ToList();

    /// <summary>Службы автостарта в common.ps1.</summary>
    [GeneratedRegex(@"\$script:MarsInfraServices\s*=\s*@\((?<value>[^)]*)\)")]
    private static partial Regex InfraPsServices();

    /// <summary>Фоновые службы автостарта в common.ps1.</summary>
    [GeneratedRegex(@"\$script:MarsInfraBackgroundServices\s*=\s*@\((?<value>[^)]*)\)")]
    private static partial Regex InfraPsBackgroundServices();

    /// <summary>Ожидание готовности инфраструктуры в common.ps1.</summary>
    [GeneratedRegex(@"\$script:MarsInfraWaitTimeout\s*=\s*(?<value>\d+)")]
    private static partial Regex InfraPsTimeout();

    /// <summary>Службы автостарта в common.sh.</summary>
    [GeneratedRegex(@"MARS_INFRA_SERVICES=""(?<value>[^""]*)""")]
    private static partial Regex InfraShServices();

    /// <summary>Фоновые службы автостарта в common.sh.</summary>
    [GeneratedRegex(@"MARS_INFRA_BACKGROUND_SERVICES=""(?<value>[^""]*)""")]
    private static partial Regex InfraShBackgroundServices();

    /// <summary>Ожидание готовности инфраструктуры в common.sh.</summary>
    [GeneratedRegex(@"MARS_INFRA_WAIT_TIMEOUT=(?<value>\d+)")]
    private static partial Regex InfraShTimeout();

    /// <summary>
    /// Одиночный <c>--filter</c> как аргумент команды: внутри
    /// <c>--filter-class</c> он не считается, и обратными кавычками тоже.
    /// </summary>
    /// <remarks>
    /// Обратные кавычки исключены намеренно: объясняющий комментарий про
    /// VSTest-фильтр нужен (иначе ловушку придётся выяснять заново), а вот
    /// передавать его команде нельзя.
    /// </remarks>
    [GeneratedRegex(@"(?<![-\w`])--filter(?![-\w`])")]
    private static partial Regex StandaloneFilter();

    /// <summary>Команда merge в начале строки.</summary>
    [GeneratedRegex(@"^(gh\s+pr\s+merge|git\s+merge|git\s+push\b.*--force)")]
    private static partial Regex MergeCommand();

    /// <summary>Значения фильтров coverlet в каноническом скрипте покрытия.</summary>
    [GeneratedRegex(@"coverlet(?:Include|Exclude|ExcludeByFile)\s*=\s*'(?<value>[^']+)'")]
    private static partial Regex CoverletFilter();

    /// <summary>Каталог отчётов покрытия в <c>vitest.config.ts</c>.</summary>
    [GeneratedRegex(@"reportsDirectory:\s*""(?<value>[^""]+)""")]
    private static partial Regex VitestReportsDirectory();

    /// <summary>Вызов помощника диалога в PowerShell-скрипте.</summary>
    [GeneratedRegex(@"Read-Mars(?:Choice|Text|Confirm)")]
    private static partial Regex WindowsPrompt();

    /// <summary>Вызов помощника диалога в bash-скрипте.</summary>
    [GeneratedRegex(@"mars_(?:read_choice|read_text|confirm)")]
    private static partial Regex UnixPrompt();

    /// <summary>
    /// Литерал варианта меню <c>Заголовок|Описание</c> в кавычках.
    /// </summary>
    /// <remarks>
    /// <c>|</c> окружён непробельными символами: так отсекаются конвейеры bash и
    /// соседние строки в кавычках, где <c>|</c> — разделитель команд. Кавычки
    /// парные и не пересекаются, поэтому литерал не выходит за свою строку.
    /// </remarks>
    [GeneratedRegex(
        @"(?<quote>[""'])(?<literal>[^""'\r\n]*[^""'\s]\|[^""'\s][^""'\r\n]*)\k<quote>"
    )]
    private static partial Regex MenuOptionLiteral();
}
