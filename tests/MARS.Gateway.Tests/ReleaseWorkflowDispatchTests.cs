namespace MARS.Gateway.Tests;

/// <summary>
/// Ручной перевыпуск релиза: единый тег и идемпотентный GitHub Release.
/// </summary>
/// <remarks>
/// В шапке <c>release-microservices.yml</c> обещано, что <c>workflow_dispatch</c>
/// перевыпускает образы под тем же тегом без создания нового. На деле джоба
/// <c>release</c> брала <c>github.ref_name</c>, а при ручном запуске на ветке это
/// <c>main</c>: CI пытался создать релиз с именем <c>main</c> вместо
/// перевыпуска <c>v0.1.0</c>. Вдобавок <c>gh release create</c> падает, если
/// релиз под тегом уже существует, поэтому второй перевыпуск подряд ломался.
///
/// Тег теперь разрешается в джобе <c>guard</c>, а релиз обновляется через
/// <c>gh release edit</c>. Тесты держат эти два свойства: они проверяют тело
/// конкретной джобы, а не файл целиком, иначе <c>needs.guard.outputs.tag</c> из
/// <c>publish</c> закрывал бы отсутствие выхода в <c>release</c>.
/// </remarks>
public class ReleaseWorkflowDispatchTests
{
    private static string ReadWorkflow() =>
        File.ReadAllText(
            ClientUiImageWorkflowTests.FindRepositoryFile(
                ".github",
                "workflows",
                "release-microservices.yml"
            )
        );

    /// <summary>
    /// Тело джобы целиком: от строки <c>  имя:</c> до начала следующей джобы.
    /// </summary>
    private static string JobBlock(string jobName)
    {
        var lines = ReadWorkflow().Split('\n');
        var start = Array.FindIndex(lines, line => line.TrimEnd('\r') == $"  {jobName}:");

        Assert.True(start >= 0, $"В release-microservices.yml нет джобы `{jobName}`.");

        var end = start + 1;

        while (end < lines.Length && !IsJobStart(lines[end]))
        {
            end++;
        }

        return string.Join('\n', lines[start..end]);
    }

    /// <summary>
    /// Джоба — ключ с двумя пробелами отступа и непробельным третьим символом.
    /// Шаги и поля джобы сдвинуты минимум на четыре пробела.
    /// </summary>
    private static bool IsJobStart(string line)
    {
        var trimmed = line.TrimEnd('\r');

        return trimmed.Length > 2
            && trimmed[0] == ' '
            && trimmed[1] == ' '
            && trimmed[2] != ' '
            && trimmed[2] != '#';
    }

    /// <summary>
    /// Команда вместе с продолжениями через <c>\</c>: от строки с её началом до
    /// первой строки без обратного слэша в конце.
    /// </summary>
    private static string CommandBlock(string body, string firstLine)
    {
        var lines = body.Split('\n');
        var start = Array.FindIndex(
            lines,
            line => line.Contains(firstLine, StringComparison.Ordinal)
        );

        Assert.True(start >= 0, $"В теле джобы нет команды `{firstLine}`.");

        var end = start;

        while (end + 1 < lines.Length && lines[end].TrimEnd('\r').EndsWith('\\'))
        {
            end++;
        }

        return string.Join('\n', lines[start..(end + 1)]);
    }

    /// <summary>
    /// Список <c>needs</c> джобы: и одной строкой, и отдельными пунктами.
    /// </summary>
    /// <remarks>
    /// <c>needs.guard.outputs.tag</c> доступен только в джобе, которая прямо
    /// зависит от <c>guard</c>: без записи в <c>needs</c> GitHub подставит пустую
    /// строку, и checkout уйдёт на голову события вместо коммита тега.
    /// </remarks>
    private static IReadOnlyList<string> Needs(string body)
    {
        var lines = body.Split('\n');
        var start = Array.FindIndex(
            lines,
            line => line.TrimEnd('\r').StartsWith("    needs:", StringComparison.Ordinal)
        );

        Assert.True(start >= 0, "У джобы нет поля needs.");

        var inline = lines[start].TrimEnd('\r')["    needs:".Length..].Trim();

        if (inline.Length > 0)
        {
            return [inline];
        }

        var needs = new List<string>();

        for (var i = start + 1; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');

            if (!line.StartsWith("      - ", StringComparison.Ordinal))
            {
                break;
            }

            needs.Add(line["      - ".Length..].Trim());
        }

        return needs;
    }

    /// <summary>
    /// Тег вычисляется один раз в <c>guard</c>: <c>inputs.tag</c>, иначе имя ref.
    /// </summary>
    /// <remarks>
    /// Пока каждая джоба решала это сама, правка одной из них молча расходилась
    /// с остальными: <c>publish</c> публиковал образы под одним тегом, а
    /// <c>release</c> создавал релиз под другим.
    /// </remarks>
    [Fact]
    public void GuardОбъявляетТегВыходомИзInputs()
    {
        var guard = JobBlock("guard");

        Assert.Contains("outputs:", guard, StringComparison.Ordinal);
        Assert.Contains("tag: ${{ steps.tag.outputs.tag }}", guard, StringComparison.Ordinal);
        Assert.Contains("id: tag", guard, StringComparison.Ordinal);
        Assert.Contains("DISPATCH_TAG: ${{ inputs.tag }}", guard, StringComparison.Ordinal);
        Assert.Contains("REF_NAME: ${{ github.ref_name }}", guard, StringComparison.Ordinal);
    }

    /// <summary>
    /// Ручной запуск на ветке без <c>inputs.tag</c> обязан падать.
    /// </summary>
    /// <remarks>
    /// Раньше в этом случае подставлялся <c>sha-&lt;short&gt;</c>, и релиз
    /// выходил под бессмысленным тегом вместо осмысленного отказа. Теперь
    /// <c>main</c>, <c>master</c> и пустой тег — ошибка с явным сообщением.
    /// </remarks>
    [Fact]
    public void GuardПадаетНаВеткеБезТега()
    {
        var guard = JobBlock("guard");

        Assert.Contains("-z \"$tag\"", guard, StringComparison.Ordinal);
        Assert.Contains("\"$tag\" = \"main\"", guard, StringComparison.Ordinal);
        Assert.Contains("\"$tag\" = \"master\"", guard, StringComparison.Ordinal);
        Assert.Contains("::error::", guard, StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>release</c> берёт тег из выхода <c>guard</c>, а не из
    /// <c>github.ref_name</c>.
    /// </summary>
    /// <remarks>
    /// Это и есть исходная поломка: на ручном запуске <c>github.ref_name</c> —
    /// ветка, поэтому CI создавал релиз <c>main</c>.
    /// </remarks>
    [Fact]
    public void ReleaseБерётТегИзGuard()
    {
        var release = JobBlock("release");

        Assert.Contains("- guard", release, StringComparison.Ordinal);
        Assert.Contains("needs.guard.outputs.tag", release, StringComparison.Ordinal);
        Assert.DoesNotContain("github.ref_name", release, StringComparison.Ordinal);
    }

    /// <summary>
    /// Повторный перевыпуск обновляет существующий релиз, а не падает.
    /// </summary>
    /// <remarks>
    /// <c>gh release create</c> не перезаписывает релиз: под существующим тегом
    /// он завершается ошибкой. Поэтому наличие релиза проверяется, и при
    /// повторном запуске вызывается <c>gh release edit</c> по тому же тегу —
    /// тег при этом двигает человек, CI его не пересоздаёт.
    ///
    /// Создание обязано остаться прежним: все релизы v0.0.1–v0.0.6.2 выходили с
    /// автогенерируемым changelog'ом, и новый релиз без него был бы регрессией.
    /// </remarks>
    [Fact]
    public void ПовторныйПеревыпускОбновляетСуществующийRelease()
    {
        var release = JobBlock("release");

        Assert.Contains("gh release view \"$tag\"", release, StringComparison.Ordinal);

        var create = CommandBlock(release, "gh release create \"$tag\"");
        Assert.Contains("--title \"MARS $tag\"", create, StringComparison.Ordinal);
        Assert.Contains("--generate-notes", create, StringComparison.Ordinal);
        Assert.Contains("--notes-file notes.md", create, StringComparison.Ordinal);

        // У gh release edit нет --generate-notes: тело задаётся только notes.md.
        var edit = CommandBlock(release, "gh release edit \"$tag\"");
        Assert.Contains("--title \"MARS $tag\"", edit, StringComparison.Ordinal);
        Assert.DoesNotContain("--generate-notes", edit, StringComparison.Ordinal);
        Assert.Contains("--notes-file notes.md", edit, StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>publish</c> тоже читает тег из <c>guard</c>, без собственной копии
    /// выбора между <c>inputs.tag</c> и <c>ref_name</c>.
    /// </summary>
    /// <remarks>
    /// Вторая копия логики разъезжается с релизом при правке одной джобы:
    /// образы уходят под одним тегом, а релиз создаётся под другим.
    /// </remarks>
    [Fact]
    public void PublishБерётТегИзGuard()
    {
        var publish = JobBlock("publish");

        Assert.Contains(
            "RELEASE_TAG: ${{ needs.guard.outputs.tag }}",
            publish,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("github.event.inputs.tag", publish, StringComparison.Ordinal);
        Assert.DoesNotContain("github.ref_name", publish, StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>publish</c> выкачивает коммит тега, а не голову ref.
    /// </summary>
    /// <remarks>
    /// На ручном запуске <c>github.sha</c> — голова <c>main</c>: без
    /// <c>ref</c> образы собирались бы из неё и уходили под тегом <c>v0.1.0</c>,
    /// расходясь с коммитом, который этим тегом помечен.
    /// </remarks>
    [Fact]
    public void PublishСобираетОбразыИзТегаGuard()
    {
        var publish = JobBlock("publish");

        Assert.Contains("ref: ${{ needs.guard.outputs.tag }}", publish, StringComparison.Ordinal);

        // sha- и OCI-метка revision обязаны описывать тот же коммит тега:
        // GITHUB_SHA при ручном запуске — голова main, и под sha-<main> уехал
        // бы образ другого коммита.
        Assert.DoesNotContain("type=sha,prefix=sha-", publish, StringComparison.Ordinal);
        Assert.Contains(
            "type=raw,value=sha-${{ steps.meta.outputs.sha }}",
            publish,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "org.opencontainers.image.revision=${{ steps.meta.outputs.sha_full }}",
            publish,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain(
            "org.opencontainers.image.revision=${{ github.sha }}",
            publish,
            StringComparison.Ordinal
        );
        Assert.Contains("sha_full=$(git rev-parse HEAD)", publish, StringComparison.Ordinal);
    }

    /// <summary>
    /// Публикация образов ждёт зелёные проверки коммита тега.
    /// </summary>
    /// <remarks>
    /// Мутационный гейт из релиза убран: он проверял одну свою сборку и ничего
    /// не говорил о сборке, тестах, покрытии и фронтенде того же коммита, а
    /// стоил часов раннера. Вместо него <c>commit-checks</c> требует, чтобы у
    /// коммита тега не было незавершённых и проваленных проверок и чтобы сам
    /// <c>ci.yml</c> прошёл на push в main.
    /// </remarks>
    [Fact]
    public void PublishЖдётПроверкиКоммита()
    {
        var publish = JobBlock("publish");

        Assert.Contains("guard", Needs(publish));
        Assert.Contains("commit-checks", Needs(publish));
    }

    /// <summary>
    /// Мутационного прогона в релизном workflow больше нет.
    /// </summary>
    /// <remarks>
    /// Stryker запускался дважды: в <c>ci.yml</c> на каждый push и ещё раз в
    /// релизе по тегу. Релизный прогон повторял уже пройденные проверки того же
    /// коммита и держал публикацию часами. Мутации остаются в <c>ci.yml</c> и
    /// учитываются в гейте как обычная проверка коммита.
    /// </remarks>
    [Fact]
    public void РелизНеГоняетМутационноеТестирование()
    {
        var workflow = ReadWorkflow();

        Assert.DoesNotContain("mutation-matrix", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("mutation-testing-release", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("run-mutation-tests", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("stryker", workflow, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Гейт читает проверки коммита тега, а не головы события.
    /// </summary>
    /// <remarks>
    /// Проверки запрашиваются у GitHub по SHA коммита тега: при ручном
    /// перевыпуске <c>GITHUB_SHA</c> — голова <c>main</c>, и по ней гейт
    /// пропустил бы красный коммит тега. <c>checks: read</c> и
    /// <c>actions: read</c> нужны, потому что <c>permissions</c> джобы заменяют
    /// права workflow целиком.
    /// </remarks>
    [Fact]
    public void ПроверкаКоммитаЧитаетПроверкиТега()
    {
        var commit = JobBlock("commit-checks");

        Assert.Contains("guard", Needs(commit));
        Assert.Contains("ref: ${{ needs.guard.outputs.tag }}", commit, StringComparison.Ordinal);
        Assert.Contains("checks: read", commit, StringComparison.Ordinal);
        Assert.Contains("actions: read", commit, StringComparison.Ordinal);
        Assert.Contains("commits/$sha/check-runs?filter=latest", commit, StringComparison.Ordinal);
        Assert.Contains(".github/workflows/ci.yml", commit, StringComparison.Ordinal);
    }

    /// <summary>
    /// Гейт не считает собственный прогон и падает на незавершённых и красных.
    /// </summary>
    /// <remarks>
    /// <c>guard</c> и <c>commit-checks</c> относятся к тому же коммиту тега.
    /// Без исключения своих джоб гейт видел бы их незавершёнными (или
    /// упавшими) и не пропускал ни один релиз. <c>neutral</c> и
    /// <c>skipped</c> остаются успехом: пропущенная по условию джоба — не
    /// проваленная проверка.
    /// </remarks>
    [Fact]
    public void ПроверкаКоммитаИсключаетСобственныйПрогон()
    {
        var commit = JobBlock("commit-checks");

        Assert.Contains("/runs/${RUN_ID}/", commit, StringComparison.Ordinal);
        Assert.Contains("if [[ \"$status\" != \"completed\" ]]", commit, StringComparison.Ordinal);
        Assert.Contains("success | neutral | skipped", commit, StringComparison.Ordinal);
        Assert.Contains("exit \"$status\"", commit, StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>guard</c> сверяет коммит тега с <c>main</c>, а не <c>$GITHUB_SHA</c>.
    /// </summary>
    /// <remarks>
    /// При ручном запуске на <c>main</c> <c>$GITHUB_SHA</c> — голова ветки, и
    /// проверка предка по ней проходила бы даже для тега из посторонней ветки.
    /// <c>^{commit}</c> обязателен: без него <c>merge-base</c> получил бы объект
    /// аннотированного тега, а не его коммит.
    /// </remarks>
    [Fact]
    public void GuardПроверяетЧтоТегВMain()
    {
        const string ancestry =
            "git merge-base --is-ancestor \"refs/tags/$TAG^{commit}\" origin/main";

        Assert.Contains(ancestry, JobBlock("guard"), StringComparison.Ordinal);

        // Ровно одно вхождение на файл: иначе Assert.Contains выше проходил бы
        // за счёт другой джобы, а в guard проверки могло не быть.
        var occurrences = ReadWorkflow().Split(ancestry).Length - 1;
        Assert.Equal(1, occurrences);
    }

    /// <summary>
    /// <c>release</c> выкачивает коммит тега: релиз — один коммит от гейта до заметок.
    /// </summary>
    [Fact]
    public void ReleaseЧекаутитКоммитТега()
    {
        var release = JobBlock("release");

        Assert.Contains("guard", Needs(release));
        Assert.Contains("ref: ${{ needs.guard.outputs.tag }}", release, StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>guard</c> проверяет существование тега и отсекает пробельный ввод.
    /// </summary>
    /// <remarks>
    /// Опечатка в ручном <c>inputs.tag</c> иначе всплывала бы только на
    /// checkout в <c>publish</c>. Тег из одних пробелов проходил проверку на
    /// пустоту и падал позже, уже внутри <c>docker/metadata-action</c>.
    ///
    /// Порядок шагов не менее важен, чем их наличие: trim обязан идти до
    /// проверки на пустоту, а <c>check-ref-format</c> — до <c>rev-parse</c>,
    /// иначе перевод строки в <c>inputs.tag</c> дойдёт до git и подделает
    /// <c>::error::</c> в логе.
    /// </remarks>
    [Fact]
    public void GuardПроверяетСуществованиеТега()
    {
        var guard = JobBlock("guard");

        Assert.Contains("TAG: ${{ steps.tag.outputs.tag }}", guard, StringComparison.Ordinal);

        var trim = guard.IndexOf("sed -e 's/^[[:space:]]*//'", StringComparison.Ordinal);
        // Именно проверка после trim: `-z` встречается ещё и в ветке выбора
        // имени ref, но нас интересует валидация уже обрезанного значения.
        var emptiness = guard.IndexOf(
            "if [ -z \"$tag\" ] || [ \"$tag\" = \"main\" ]",
            StringComparison.Ordinal
        );
        var refFormat = guard.IndexOf(
            "git check-ref-format \"refs/tags/$TAG\"",
            StringComparison.Ordinal
        );
        var revParse = guard.IndexOf(
            "git rev-parse --verify --quiet \"refs/tags/$TAG\"",
            StringComparison.Ordinal
        );

        Assert.True(trim >= 0, "В guard нет trim пробелов вокруг тега.");
        Assert.True(emptiness >= 0, "В guard нет проверки тега на пустоту.");
        Assert.True(refFormat >= 0, "В guard нет git check-ref-format для тега.");
        Assert.True(revParse >= 0, "В guard нет git rev-parse для тега.");

        Assert.True(trim < emptiness, "Trim должен идти до проверки тега на пустоту.");
        Assert.True(emptiness < refFormat, "Проверка на пустоту должна идти до check-ref-format.");
        Assert.True(refFormat < revParse, "check-ref-format должен идти до git rev-parse.");
    }

    /// <summary>
    /// <c>concurrency</c> группирует запуски по разрешённому тегу, а не по ref.
    /// </summary>
    /// <remarks>
    /// Ручной запуск на <c>main</c> с <c>inputs.tag=v0.1.0</c> и push тега
    /// <c>v0.1.0</c> — один и тот же релиз. В разных группах они могли бы
    /// параллельно писать одни теги образов и тело GitHub Release.
    /// </remarks>
    [Fact]
    public void ConcurrencyГруппируетПоТегу()
    {
        Assert.Contains(
            "group: release-microservices-${{ github.event.inputs.tag || github.ref_name }}",
            ReadWorkflow(),
            StringComparison.Ordinal
        );
    }
}
