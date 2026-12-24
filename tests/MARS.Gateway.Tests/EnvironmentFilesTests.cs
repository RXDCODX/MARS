using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MARS.TestKit;
using Xunit;

namespace MARS.Gateway.Tests;

/// <summary>
/// Договорённости двух файлов окружения: <c>.env.development</c> и
/// <c>.env.production</c> с шаблонами рядом.
/// </summary>
/// <remarks>
/// <para>
/// Раньше окружение было одно: <c>.env</c>, который compose читал сам, плюс
/// <c>.env.example</c> в репозитории. Назвать его «одним файлом» было можно
/// только пока стенд был единственным. Теперь сред две, и каждая соответствует
/// своему <c>ASPNETCORE_ENVIRONMENT</c>: <c>docker-compose.dev.yml</c> ставит
/// <c>Development</c> (сервисы читают <c>appsettings.Development.json</c>), а
/// <c>docker-compose.yml</c> — <c>Production</c>.
/// </para>
/// <para>
/// Что проверяется и почему — каждая проверка закрывает способ, которым такой
/// разъезд происходит молча:
/// </para>
/// <list type="bullet">
/// <item>
/// набор ключей в двух шаблонах совпадает: переменная, добавленная в один шаблон,
/// не появится в боевом стенде, и compose отдаст <c>:-</c>-дефолт — то есть
/// сервис поднимется с пустым паролем или без токена;
/// </item>
/// <item>
/// каждая <c>${ПЕРЕМЕННАЯ}</c> из compose есть в обоих шаблонах: compose
/// подставляет значения из файла окружения, а не из воздуха;
/// </item>
/// <item>
/// боевой шаблон не повторяет dev-значения секретов: шаблон лежит в
/// репозитории, и dev-пароль, оставшийся в боевом шаблоне, — это не «удобно»,
/// а пароль стенда на боевом хосте;
/// </item>
/// <item>
/// реальные файлы окружений игнорируются git, а шаблоны — нет: правило на
/// <c>.env.*</c> должно быть широким, иначе новое окружение уедет в коммит
/// целиком, вместе с токенами;
/// </item>
/// <item>
/// <c>.dockerignore</c> не пускает файлы окружений в контекст сборки: паттерн
/// <c>**/.env</c> ловит ровно один файл, а не <c>.env.development</c>;
/// </item>
/// <item>
/// скрипты и CI передают compose <c>--env-file</c> и называют нужное окружение:
/// без флага compose возьмёт дефолтный <c>.env</c>, которого в репозитории уже
/// нет, и стенд поднимется на пустых значениях по умолчанию;
/// </item>
/// </list>
/// <para>
/// Файлы читаются через <see cref="ClientUiImageWorkflowTests.FindRepositoryFile"/>:
/// копировать их в выход теста не нужно, а путь вглубь от <c>bin/Release</c>
/// рассыпался бы при смене конфигурации сборки.
/// </para>
/// </remarks>
[ExcludeFromCodeCoverage]
public partial class EnvironmentFilesTests
{
    /// <summary>Шаблоны окружений: имя файла — среда.</summary>
    private static readonly string[] Templates =
    [
        ".env.development.example",
        ".env.production.example",
    ];

    /// <summary>Реальные файлы окружений: имя файла — среда.</summary>
    private static readonly string[] RealFiles = [".env.development", ".env.production"];

    /// <summary>
    /// Скрипты, которые поднимают стенд и потому обязаны знать про файл окружения.
    /// </summary>
    private static readonly string[] StackScripts =
    [
        "scripts/windows/stack.ps1",
        "scripts/unix/stack.sh",
        "scripts/windows/common.ps1",
        "scripts/unix/common.sh",
        "scripts/windows/e2e.ps1",
        "scripts/unix/e2e.sh",
    ];

    /// <summary>
    /// Ключи, которые в боевом шаблоне обязаны быть пустыми — по имени, а не
    /// списком.
    /// </summary>
    /// <remarks>
    /// Список ключей в тесте протухает тихо: сервис добавляет
    /// <c>SERVICE_API_KEY</c>, боевой шаблон забывают обнулить, проверка остаётся
    /// зелёной, потому что она сверяет не то, что важно. Правило по суффиксу
    /// ловит новый секрет без правки теста, а конкретные имена держатся в списке
    /// исключений: <c>SHIKIMORI_CLIENT_NAME</c> и <c>MEDIA_GIT_BRANCH</c> — не
    /// секреты, но стендовые значения их тоже не должны уезжать в репозиторий.
    /// </remarks>
    private static readonly string[] SecretSuffixes =
    [
        "PASSWORD",
        "TOKEN",
        "SECRET",
        "API_KEY",
        "CLIENT_ID",
        "OAUTH",
        "CONNECTION_STRING",
        "GIT_USERNAME",
    ];

    /// <summary>Ключи вне правила, которые всё равно обязаны быть пустыми.</summary>
    private static readonly string[] ExtraSecrets = ["SHIKIMORI_CLIENT_NAME", "MEDIA_GIT_BRANCH"];

    /// <summary>Считается ли ключ секретом.</summary>
    private static bool IsSecret(string key) =>
        ExtraSecrets.Contains(key, StringComparer.Ordinal)
        || SecretSuffixes.Any(suffix => key.EndsWith(suffix, StringComparison.Ordinal));

    /// <summary>
    /// Файлы, где в репозитории живёт запуск стенда: compose-файлы, CI и
    /// документация. Скрипты <c>scripts/</c> в список не входят — их читают
    /// <c>СкриптыНазываютНужноеОкружение</c> и
    /// <c>ОбщийКодВыбираетФайлОкруженияПоПрофилю</c> напрямую.
    /// </summary>
    /// <remarks>
    /// Проверяется не список скриптов, а то, что читает человек и что исполняет
    /// CI: раньше здесь стояли <c>scripts/windows/*</c> и <c>scripts/unix/*</c>,
    /// которых ещё не было, — два теста падали с FileNotFoundException и молча
    /// закрывали договор, который на самом деле проверяем ниже.
    /// </remarks>
    private static readonly string[] StandEntryPoints =
    [
        "docker-compose.yml",
        "docker-compose.dev.yml",
        "docker-compose.e2e.yml",
        "docker-compose.release.yml",
        ".github/workflows/ci.yml",
        "README.md",
        "AGENTS.md",
        "docs/services/media-storage-git-token.md",
    ];

    /// <summary>
    /// Набор ключей в двух шаблонах обязан совпадать.
    /// </summary>
    /// <remarks>
    /// Расхождение не роняет сборку и не роняет стенд: <c>docker-compose.yml</c>
    /// подставляет <c>${ПЕРЕМЕННАЯ:-значение}</c>, и стенд поднимается — только с
    /// dev-паролем вместо боевого или вовсе без токена. Обнаруживается это на
    /// боевом хосте, то есть позже всего.
    /// </remarks>
    [Fact]
    public void НаборКлючейВШаблонахСовпадает()
    {
        var development = KeysOf(Templates[0]);
        var production = KeysOf(Templates[1]);

        var missingInProduction = development.Except(production, StringComparer.Ordinal).ToList();
        var missingInDevelopment = production.Except(development, StringComparer.Ordinal).ToList();

        var mismatch = string.Join(
            "\n",
            missingInProduction.Select(key => $"  отсутствует в {Templates[1]}: {key}"),
            missingInDevelopment.Select(key => $"  отсутствует в {Templates[0]}: {key}")
        );

        Assert.True(
            missingInProduction.Count == 0 && missingInDevelopment.Count == 0,
            "Наборы ключей в шаблонах окружений разошлись:\n" + mismatch
        );
    }

    /// <summary>
    /// Каждая переменная, которую compose подставляет, есть в обоих шаблонах.
    /// </summary>
    /// <remarks>
    /// Состав переменных берётся из самого <c>docker-compose.yml</c>, а не из
    /// списка в тесте: список разошёлся бы с compose при первом же новом сервисе,
    /// и ровно его переменной в шаблонах не окажется.
    /// </remarks>
    [Fact]
    public void ВсеПеременныеComposeЕстьВШаблонах()
    {
        var compose = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.yml")
        );
        var referenced = ComposeVariable()
            .Matches(compose)
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            referenced.Count > 0,
            "В docker-compose.yml не найдено ни одной ${ПЕРЕМЕННАЯ}."
        );

        foreach (var template in Templates)
        {
            var keys = KeysOf(template).ToHashSet(StringComparer.Ordinal);
            keys.UnionWith(KeysOf(".constants"));
            var missing = referenced.Where(key => !keys.Contains(key)).ToList();

            Assert.True(
                missing.Count == 0,
                $"В {template} и .constants нет переменных, которые подставляет docker-compose.yml: "
                    + string.Join(", ", missing)
                    + ". Compose возьмёт значение по умолчанию, и стенд поднимется не с тем."
            );
        }
    }

    /// <summary>
    /// Общие константы не дублируются в шаблонах окружений.
    /// </summary>
    /// <remarks>
    /// Два источника одного значения расходятся молча: правка в `.env` не видна
    /// в `.constants` и наоборот. Ключ, переехавший в `.constants`, обязан быть
    /// удалён из обоих шаблонов.
    /// </remarks>
    [Fact]
    public void ОбщиеКонстантыНеДублируютсяВШаблонах()
    {
        var constants = KeysOf(".constants").ToHashSet(StringComparer.Ordinal);

        foreach (var template in Templates)
        {
            var duplicated = KeysOf(template)
                .Where(key => constants.Contains(key))
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToList();

            Assert.True(
                duplicated.Count == 0,
                $"{template} повторяет ключи .constants: " + string.Join(", ", duplicated)
            );
        }
    }

    /// <summary>
    /// Каталог с медиа обязателен, а Alerts и OBS не запускаются до его проверки.
    /// </summary>
    [Fact]
    public void MediaStorageHostRepositoryIsMandatoryBeforeAlertWritersStart()
    {
        var compose = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.yml")
        );

        Assert.Equal(3, Regex.Matches(compose, @"\$\{MEDIA_STORAGE_HOST_PATH:\?").Count);
        Assert.Equal(
            2,
            Regex.Matches(compose, @"media-storage: \{ condition: service_healthy \}").Count
        );

        foreach (var file in Templates)
        {
            var values = ValuesOf(file);
            Assert.True(
                values.TryGetValue("MEDIA_STORAGE_HOST_PATH", out var path)
                    && !string.IsNullOrWhiteSpace(path),
                $"{file} должен задавать непустой MEDIA_STORAGE_HOST_PATH."
            );
        }
    }

    /// <summary>
    /// Боевой шаблон не содержит dev-значений секретов.
    /// </summary>
    /// <remarks>
    /// Проверяется не «значение выглядит слабым», а конкретный долг: шаблон лежит
    /// в репозитории, и перенесённое в него <c>mars</c> — это пароль, который
    /// любой может подставить. Секрет в боевом шаблоне обязан быть пустым: его
    /// заполняют в <c>.env.production</c>, который в git не попадает.
    /// </remarks>
    [Fact]
    public void БоевойШаблонНеСодержитСекретов()
    {
        var values = ValuesOf(Templates[1]);

        var secrets = values
            .Keys.Where(IsSecret)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            secrets.Count > 0,
            "В боевом шаблоне не найдено ни одного ключа, похожего на секрет."
                + " Значит правило по суффиксу разъехалось с составом шаблона,"
                + " и проверка никого не защищает."
        );

        var filled = secrets
            .Where(key => !string.IsNullOrWhiteSpace(values[key]))
            .Select(key => $"  {key}={values[key]}")
            .ToList();

        Assert.True(
            filled.Count == 0,
            "В боевом шаблоне секреты обязаны быть пустыми — их заполняют в"
                + " .env.production, который в git не попадает:\n"
                + string.Join("\n", filled)
        );
    }

    /// <summary>
    /// Реальные файлы окружений игнорируются git, шаблоны — нет.
    /// </summary>
    /// <remarks>
    /// Проверяется текст правил, а не результат <c>git check-ignore</c>: правило
    /// обязано быть широким (<c>.env.*</c>), иначе новое окружение, добавленное без
    /// правки <c>.gitignore</c>, уедет в коммит целиком — вместе с токенами.
    /// </remarks>
    [Fact]
    public void GitРазличаетРеальныеФайлыИШаблоны()
    {
        var gitignore = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(".gitignore")
        );

        AssertRule(gitignore, ".env", "точный файл .env должен игнорироваться");
        AssertRule(gitignore, ".env.*", "все .env.<среда> должны игнорироваться широким правилом");
        AssertRule(
            gitignore,
            "!.env.*.example",
            "шаблоны .env.<среда>.example обязаны быть в репозитории"
        );
    }

    /// <summary>
    /// Файлы окружений не попадают в контекст сборки образа.
    /// </summary>
    /// <remarks>
    /// Старое правило <c>**/.env</c> ловит ровно файл <c>.env</c>. С двумя
    /// окружениями оно перестало работать, а токены в контексте сборки — это они в
    /// слое <c>COPY</c> и в кэше сборщика.
    /// </remarks>
    [Fact]
    public void DockerignoreИсключаетФайлыОкружений()
    {
        var dockerignore = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(".dockerignore")
        );

        AssertRule(dockerignore, "**/.env", "точный файл .env должен исключаться");
        AssertRule(
            dockerignore,
            "**/.env.*",
            "Файлы .env.development и .env.production должны исключаться: **/.env их не ловит"
        );
    }

    /// <summary>
    /// Файл окружения выбирается в общем коде скриптов — по тому же переключателю,
    /// что и compose-файл.
    /// </summary>
    /// <remarks>
    /// Выбор живёт в <c>common.*</c>, а не в каждом скрипте: иначе стенд, e2e и
    /// любой будущий сценарий подняли бы стенд на разных секретах, и разошлись
    /// бы молча. <c>docker-compose.dev.yml</c> ставит
    /// <c>ASPNETCORE_ENVIRONMENT=Development</c>, а <c>docker-compose.yml</c> —
    /// <c>Production</c>, поэтому <c>-Dev</c> выбирает и compose-файл, и файл
    /// окружения: разъехаться могут только два переключателя подряд, а их один.
    /// </remarks>
    [Fact]
    public void ОбщийКодВыбираетФайлОкруженияПоПрофилю()
    {
        var shared = new[] { "scripts/windows/common.ps1", "scripts/unix/common.sh" };

        foreach (var script in shared)
        {
            var text = File.ReadAllText(ClientUiImageWorkflowTests.FindRepositoryFile(script));

            Assert.True(
                text.Contains("--env-file", StringComparison.Ordinal),
                $"{script} не передаёт compose --env-file: compose возьмёт дефолтный .env, которого нет."
            );

            foreach (var file in RealFiles)
            {
                Assert.True(
                    text.Contains(file, StringComparison.Ordinal),
                    $"{script} не упоминает {file}: профиль окружения в нём не выбирается."
                );
            }
        }
    }

    /// <summary>
    /// Скрипты стенда называют файл окружения своей среды и не возвращаются к
    /// удалённому легаси <c>.env.example</c>.
    /// </summary>
    /// <remarks>
    /// <c>.env.example</c> удалён: шаблоны сред — <c>.env.development.example</c> и
    /// <c>.env.production.example</c>. Скрипты <c>stack</c>/<c>e2e</c> обязаны
    /// упоминать файл своей среды, а не легаси-имя; проверка на отсутствие
    /// <c>.env.example</c> остаётся как регрессионный барьер.
    /// </remarks>
    [Fact]
    public void СкриптыНазываютНужноеОкружение()
    {
        foreach (var script in StackScripts)
        {
            var text = File.ReadAllText(ClientUiImageWorkflowTests.FindRepositoryFile(script));

            var required = script.Contains("e2e", StringComparison.Ordinal)
                ? [".env.production"]
                : RealFiles;

            foreach (var file in required)
            {
                Assert.True(
                    text.Contains(file, StringComparison.Ordinal),
                    $"{script} не упоминает {file}."
                );
            }

            Assert.DoesNotContain(".env.example", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Ни compose, ни CI не велят копировать удалённый легаси <c>.env.example</c>.
    /// </summary>
    /// <remarks>
    /// Легаси-файл <c>.env.example</c> удалён; шаблоны сред —
    /// <c>.env.development.example</c> и <c>.env.production.example</c>. Проверка
    /// остаётся регрессионным барьером: инструкция <c>cp .env.example</c> или любая
    /// ссылка на него в compose/CI вернула бы нерабочую схему без среды.
    /// </remarks>
    [Fact]
    public void ComposeИCiНеВелятКопироватьШаблонБезСреды()
    {
        var files = new List<string>
        {
            "docker-compose.yml",
            "docker-compose.dev.yml",
            "docker-compose.e2e.yml",
            "docker-compose.release.yml",
            ".github/workflows/ci.yml",
        };

        var stale = files
            .Select(file =>
                (
                    File: file,
                    Text: File.ReadAllText(ClientUiImageWorkflowTests.FindRepositoryFile(file))
                )
            )
            .Where(pair =>
                pair.Text.Contains(".env.example", StringComparison.Ordinal)
                || pair.Text.Contains("cp .env ", StringComparison.Ordinal)
            )
            .Select(pair => "  " + pair.File)
            .ToList();

        Assert.True(
            stale.Count == 0,
            "Compose и CI всё ещё ссылаются на шаблон без среды — инструкция не сработает:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, stale)
        );
    }

    /// <summary>
    /// Любой запуск стенда в репозитории называет файл окружения явно.
    /// </summary>
    /// <remarks>
    /// Без <c>--env-file</c> compose берёт дефолтный <c>.env</c>, которого в
    /// репозитории уже нет, и стенд поднимается на пустых значениях по умолчанию:
    /// в e2e это означало пустые пароли ролей postgres и падение первого сервиса.
    /// Проверяются строки, команда которых начинается с <c>docker compose</c> и
    /// поднимает стенд (<c>up</c>): включая шапки compose-файлов, где команда
    /// тоже копируется. Проза «<c>docker compose падал с «Bind for …» failed»</c>
    /// и команда <c>docker compose ps</c> под проверку не попадают — первое
    /// описание случившегося, второе стенд не поднимает.
    /// </remarks>
    [Fact]
    public void ЗапускСтендаВсегдаНазываетФайлОкружения()
    {
        var missing = new List<string>();

        foreach (
            var file in StandEntryPoints.Select(file =>
                (
                    File: file,
                    Lines: File.ReadAllLines(ClientUiImageWorkflowTests.FindRepositoryFile(file))
                )
            )
        )
        {
            for (var index = 0; index < file.Lines.Length; index++)
            {
                var line = file.Lines[index].TrimStart('#', ' ', '\t').Trim();
                var startsCompose =
                    line.StartsWith("docker compose", StringComparison.Ordinal)
                    || line.StartsWith("run: docker compose", StringComparison.Ordinal);

                if (!startsCompose || !UpCommand().IsMatch(line))
                {
                    continue;
                }

                if (!line.Contains("--env-file", StringComparison.Ordinal))
                {
                    missing.Add($"  {file.File}:{index + 1}: {line}");
                }
            }
        }

        Assert.True(
            missing.Count == 0,
            "Запуск стенда без --env-file — compose возьмёт дефолтный .env, которого"
                + " в репозитории нет, и поднимет стенд на пустых значениях:\n"
                + string.Join("\n", missing)
        );
    }

    /// <summary>
    /// Ни один файл не ссылается на скрипты, которых в репозитории нет.
    /// </summary>
    /// <remarks>
    /// Ссылка выглядит безобидно и стоит в README как инструкция к запуску, но
    /// человек идёт выполнять её и упирается в отсутствующий файл. Проверка
    /// ловит ровно это: каждый путь <c>scripts/windows/*</c> и
    /// <c>scripts/unix/*</c>, названный в документации, обязан существовать —
    /// опечатка в имени скрипта не роняет сборку, а молча отдаёт 404 или
    /// «файл не найден» уже у человека за клавиатурой.
    /// </remarks>
    [Fact]
    public void СсылкиНаСкриптыВедутВРепозиторий()
    {
        var dangling = new List<string>();

        foreach (
            var file in StandEntryPoints.Select(file =>
                (
                    File: file,
                    Text: File.ReadAllText(ClientUiImageWorkflowTests.FindRepositoryFile(file))
                )
            )
        )
        {
            foreach (Match match in ScriptPath().Matches(file.Text))
            {
                var path = match.Groups["path"].Value.Replace('\\', '/');

                if (!RepositoryFile.Exists(path))
                {
                    dangling.Add($"  {file.File}: {path}");
                }
            }
        }

        Assert.True(
            dangling.Count == 0,
            "Файлы ссылаются на скрипты, которых в репозитории нет:\n" + string.Join("\n", dangling)
        );
    }

    /// <summary>
    /// Стенд в CI получает пароли, которых нет в боевом шаблоне.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Боевой шаблон держит пароли пустыми намеренно, а
    /// <c>01-databases.sh</c> отказывается создавать базы, пока пуст хоть один из
    /// них. Стенд в CI значит запускается из этого шаблона, и без заданных
    /// паролей postgres остаётся нездоровым, а задача падает на
    /// <c>dependency failed to start</c> — то есть красным проходит не тест, а
    /// развёртывание.
    /// </para>
    /// <para>
    /// Значит список ключей, которые CI обязан задать, берётся из самого шаблона,
    /// а не пишется в тесте: новая роль в базах без правки теста иначе уехала бы
    /// в боевой стенд с пустым паролем и уронила его.
    /// </para>
    /// </remarks>
    [Fact]
    public void СтендВCiПолучаетПаролиИзШаблона()
    {
        var workflow = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(".github", "workflows", "ci.yml")
        );

        var values = ValuesOf(Templates[1]);

        var required = values
            .Keys.Where(key => BootstrapSecrets.Contains(key, StringComparer.Ordinal))
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(required);

        var missing = required.Where(key => !HasBootstrapValue(workflow, key)).ToList();

        Assert.True(
            missing.Count == 0,
            "В задаче e2e не заданы переменные с пустым значением в боевом шаблоне:"
                + Environment.NewLine
                + "  "
                + string.Join(Environment.NewLine + "  ", missing)
                + Environment.NewLine
                + "Без них 01-databases.sh не создаст базы, postgres останется нездоровым,"
                + " и задача упадёт на развёртывании, а не на тесте."
                + " Список берётся из "
                + Templates[1]
                + ": новый ключ без значения попадёт сюда сам."
        );
    }

    /// <summary>Ключи, без которых стенд не поднимется: пароли баз и брокера.</summary>
    /// <remarks>
    /// Не все секреты: токены Twitch, Telegram и git-репозитория могут быть пустыми,
    /// сервис стартует и молча отключает соответствующую функцию. А вот пустой
    /// пароль роли или брокера — это либо отказ <c>db-init</c>, либо ACCESS_REFUSED
    /// у брокера.
    /// </remarks>
    private static readonly string[] BootstrapSecrets =
    [
        "POSTGRES_PASSWORD",
        "RABBITMQ_PASSWORD",
        "MARS_TWITCH_PASSWORD",
        "MARS_WAIFU_PASSWORD",
        "MARS_CHAT_PASSWORD",
        "MARS_MEDIA_PASSWORD",
        "MARS_SCOREBOARD_PASSWORD",
        "MARS_MEDIASTORAGE_PASSWORD",
        "MARS_SHIKIMORI_PASSWORD",
        "MARS_SETTINGS_PASSWORD",
        "MARS_STEAM_PASSWORD",
        "MARS_TEKKEN_PASSWORD",
        "MARS_ADMIN_PASSWORD",
        "MARS_ALERTS_PASSWORD",
        "MARS_COMMANDS_PASSWORD",
        "MARS_YOUTUBE_PASSWORD",
    ];

    /// <summary>
    /// Ключ с непустым значением в блоке <c>env:</c> задачи. Проверяет сам тест,
    /// разбирающий <c>ci.yml</c> строкой регулярки: значение после двоеточия
    /// обязано быть непустым, иначе <c>KEY:</c> без ничего — это объявление пустой
    /// переменной, то есть ровно тот дефект, который проверка ищет.
    /// </summary>
    /// <remarks>
    /// Регулярка применяется к ключу из шаблона, поэтому ключ экранируется: имя
    /// переменной приходит из файла, а не из константы теста.
    /// </remarks>
    private static bool HasBootstrapValue(string workflow, string key) =>
        Regex.IsMatch(
            workflow,
            $@"^[ \t]*{Regex.Escape(key)}:[ \t]*\S",
            RegexOptions.Multiline | RegexOptions.IgnoreCase
        );

    /// <summary>Ключи окружения из файла: строки <c>КЛЮЧ=значение</c>.</summary>
    private static List<string> KeysOf(string file) => [.. Read(file).Keys];

    /// <summary>Значения окружения из файла: строки <c>КЛЮЧ=значение</c>.</summary>
    private static Dictionary<string, string> ValuesOf(string file) => Read(file);

    /// <summary>Читает файл окружения как словарь.</summary>
    /// <remarks>
    /// Комментарии и пустые строки пропускаются, значение по первому <c>=</c>:
    /// секрет с <c>=</c> внутри не должен распадаться на два ключа. Дубликат
    /// ключа — не ошибка этого разбора: последний выигрывает, ровно как и в
    /// docker compose.
    /// </remarks>
    private static Dictionary<string, string> Read(string file)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);

        var path = ClientUiImageWorkflowTests.FindRepositoryFile(file);

        foreach (var line in File.ReadAllLines(path))
        {
            var trimmed = line.Trim();

            if (trimmed.Length > 0 && trimmed[0] != '#')
            {
                var separator = trimmed.IndexOf('=');

                if (separator > 0)
                {
                    result[trimmed[..separator].Trim()] = trimmed[(separator + 1)..].Trim();
                }
            }
        }

        return result;
    }

    /// <summary>Требует наличия правила среди строк <c>.gitignore</c>/<c>.dockerignore</c>.</summary>
    private static void AssertRule(string text, string rule, string message)
    {
        var present = text.Split('\n')
            .Select(line => line.Trim().TrimEnd('\r'))
            .Contains(rule, StringComparer.Ordinal);

        Assert.True(present, message + $" (ожидалась строка «{rule}»).");
    }

    /// <summary>
    /// Egress в mars-prod идёт через локальный мост, а не напрямую во внешний
    /// mihomo: иначе остановка внешнего контейнера оставила бы сервисы без
    /// исходящего трафика. Мост обязан иметь DIRECT как запасной путь и не
    /// тянуть подписку сам.
    /// </summary>
    [Fact]
    public void EgressИдётЧерезЛокальныйМостСFailOpen()
    {
        var compose = File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile("docker-compose.yml")
        );

        Assert.Contains(
            "HTTP_PROXY: \"http://egress-proxy:7890\"",
            compose,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "HTTPS_PROXY: \"http://egress-proxy:7890\"",
            compose,
            StringComparison.Ordinal
        );
        Assert.Contains("server: host.docker.internal", compose, StringComparison.Ordinal);
        Assert.Contains("type: fallback", compose, StringComparison.Ordinal);
        Assert.Contains("- DIRECT", compose, StringComparison.Ordinal);
        Assert.DoesNotContain("proxy-providers", compose, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\$\{(?<name>[A-Za-z0-9_]+)")]
    private static partial Regex ComposeVariable();

    /// <summary>Подкоманда, которая поднимает стенд.</summary>
    [GeneratedRegex(@"\bup\b")]
    private static partial Regex UpCommand();

    /// <summary>Путь к скрипту стенда в любом написании слэшей.</summary>
    [GeneratedRegex(@"(?<path>scripts[\\/](?:windows|unix)[\\/][A-Za-z0-9_.-]+)")]
    private static partial Regex ScriptPath();
}
