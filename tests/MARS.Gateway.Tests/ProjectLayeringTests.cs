namespace MARS.Gateway.Tests;

using System.Text;
using System.Text.Json;
using System.Xml.Linq;

/// <summary>
/// Имя проекта, папка и namespace — одно и то же; логическое разделение следует за владельцем.
/// </summary>
/// <remarks>
/// <para>
/// Соглашение описано в skill <c>mars-project-structure</c>:
/// <c>MARS.&lt;Project&gt;.&lt;LogicalDivision&gt;[.&lt;Submodule&gt;]</c>.
/// Логическое разделение — одно из шести разрешённых, подмодуль только один.
/// Для существующего контейнера модулей scope может быть составным:
/// <c>MARS.Modules.Alerts.Application.Adhd</c>. Нарушение не ломает сборку,
/// поэтому правило проверяется тестом, а не только документацией.
/// </para>
/// <para>
/// Legacy-проекты перечислены в <see cref="Pending"/>. Список сокращается
/// по мере их предметного рефакторинга и переименования.
/// </para>
/// </remarks>
public class ProjectLayeringTests
{
    /// <summary>Существующие проекты, которые ещё не приведены к новой грамматике.</summary>
    /// <remarks>
    /// Legacy-проекты нормализуются по мере предметного рефакторинга. Убирать имя
    /// отсюда нужно только после переименования проекта, папки и всех ссылок.
    /// </remarks>
    private static readonly HashSet<string> Pending = new(StringComparer.Ordinal)
    {
        "MARS.Gateway",
        "MARS.Platform.Infrastructure.Observability.Logging",
        "MARS.Platform.Infrastructure.Observability.Telemetry",
        "MARS.Platform.Infrastructure.Web.AspNetCore",
    };

    /// <summary>Семь допустимых логических разделений.</summary>
    private static readonly HashSet<string> Divisions = new(StringComparer.Ordinal)
    {
        "Domain",
        "Api",
        "Models",
        "Application",
        "Infrastructure",
        "Presentation",
        "Extensions",
    };

    /// <summary>Обобщённые технические категории не являются подмодулями.</summary>
    private static readonly HashSet<string> GenericSubmodules = new(StringComparer.Ordinal)
    {
        "Integrations",
        "Persistence",
        "Messaging",
        "Clients",
        "Observability",
        "Web",
    };

    /// <summary>Библиотеки, которым слой не нужен, — список закрытый.</summary>
    private static readonly HashSet<string> Layerless = new(StringComparer.Ordinal)
    {
        "MARS.Shared.Kernel",
        "MARS.Shared.Contracts",
        "MARS.Shared.Constants",
        "MARS.TestKit",
    };

    /// <summary>
    /// Каждый <c>.csproj</c> лежит в папке со своим именем.
    /// </summary>
    /// <remarks>
    /// Папка — это путь в решении и в <c>using</c>: файл проекта
    /// <c>MARS.Modules.Alerts.Api.csproj</c> в папке <c>MARS.Alerts</c> собирается,
    /// но найти его по имени сборки в дереве нельзя.
    /// </remarks>
    [Fact]
    public void ИмяПроектаСовпадаетСПапкой()
    {
        var mismatches = Projects()
            .Where(project =>
                !string.Equals(
                    project.Name,
                    Path.GetFileName(Path.GetDirectoryName(project.Path)),
                    StringComparison.Ordinal
                )
            )
            .Select(project => project.Name)
            .ToList();

        Assert.True(
            mismatches.Count == 0,
            $"Проект лежит не в своей папке: {string.Join(", ", mismatches)}."
        );
    }

    /// <summary>
    /// Вне <see cref="Pending"/> имя проекта соответствует грамматике слоёв.
    /// </summary>
    /// <remarks>
    /// Тестовый проект — исключение: он остаётся <c>MARS.&lt;Сервис&gt;.Tests</c>,
    /// потому что это имя обязательного статуса в branch protection.
    /// </remarks>
    [Fact]
    public void ПереведённыеПроектыСоблюдаютГрамматику()
    {
        var violations = Projects()
            .Where(project => project.Name is not null && !Pending.Contains(project.Name))
            .Where(project => !Conforms(project.Name!, project.IsTest))
            .Select(project => project.Name!)
            .ToList();

        Assert.True(
            violations.Count == 0,
            "Не соответствуют грамматике: " + string.Join(", ", violations) + "."
        );
    }

    /// <summary>
    /// <see cref="Pending"/> содержит только реально существующие и всё ещё
    /// несоответствующие проекты.
    /// </summary>
    /// <remarks>
    /// Без этой проверки список исключений живёт своей жизнью: переименованный
    /// проект остаётся в нём навсегда, а новый несоответствующий проект
    /// добавляется «на минутку».
    /// </remarks>
    [Fact]
    public void PendingНеСодержитЛишнихЗаписей()
    {
        var projects = Projects().Where(project => project.Name is not null).ToList();

        var stale = Pending
            .Where(name =>
                projects.All(project =>
                    !string.Equals(project.Name, name, StringComparison.Ordinal)
                )
            )
            .ToList();

        var conforming = Pending
            .Where(name =>
                projects.Any(project =>
                    string.Equals(project.Name, name, StringComparison.Ordinal)
                    && Conforms(project.Name!, project.IsTest)
                )
            )
            .ToList();

        Assert.True(
            stale.Count == 0,
            $"В Pending остались несуществующие проекты: {string.Join(", ", stale)}."
        );
        Assert.True(
            conforming.Count == 0,
            $"В Pending остались уже переведённые проекты: {string.Join(", ", conforming)}."
        );
    }

    /// <summary>Ни один проект не переопределяет <c>RootNamespace</c>.</summary>
    /// <remarks>
    /// Переопределение разводит имя сборки и namespace — ровно то, что схема
    /// запрещает. Проверка по тексту <c>.csproj</c>: свойство объявляется там.
    /// </remarks>
    [Fact]
    public void RootNamespaceНеПереопределяется()
    {
        var overrides = Projects()
            .Where(project =>
                File.ReadAllText(project.Path).Contains("<RootNamespace>", StringComparison.Ordinal)
            )
            .Select(project => project.DisplayPath)
            .ToList();

        Assert.True(
            overrides.Count == 0,
            $"RootNamespace переопределён: {string.Join(", ", overrides)}."
        );
    }

    [Fact]
    public void ПредупрежденияОСоседнихInfrastructure()
    {
        foreach (var sourceProject in Projects().Where(project => !project.IsTest))
        {
            if (ClassifyProject(sourceProject.Name!) != "Infrastructure")
            {
                continue;
            }

            XDocument document;
            try
            {
                document = XDocument.Load(sourceProject.Path);
            }
            catch
            {
                continue;
            }

            foreach (var reference in document.Descendants("ProjectReference"))
            {
                var include = (reference.Attribute("Include")?.Value ?? string.Empty).Replace(
                    '\\',
                    '/'
                );
                var targetName = Path.GetFileNameWithoutExtension(include);
                if (ClassifyProject(targetName) != "Infrastructure")
                {
                    continue;
                }

                Console.WriteLine(
                    $"WARNING: sibling Infrastructure reference: {sourceProject.Name} -> {targetName}"
                );
            }
        }

        Assert.True(true);
    }

    [Fact]
    public void ЗапрещённыеНаправленияProjectReference()
    {
        var actual = CollectProjectReferenceViolations();
        var baseline = LoadProjectDependencyBaseline();

        if (
            string.Equals(
                Environment.GetEnvironmentVariable("UPDATE_PROJECT_DEPENDENCY_BASELINE"),
                "1",
                StringComparison.Ordinal
            )
        )
        {
            WriteProjectDependencyBaseline(baselinePath: null, actual);
            return;
        }

        var actualKeys = actual.Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        var baselineKeys = baseline.Select(item => item.Key).ToHashSet(StringComparer.Ordinal);

        var newViolations = actual.Where(item => !baselineKeys.Contains(item.Key)).ToList();
        var staleEntries = baseline.Where(item => !actualKeys.Contains(item.Key)).ToList();

        Assert.True(
            newViolations.Count == 0,
            "Новые запрещённые ProjectReference: "
                + string.Join("; ", newViolations.Select(item => item.Describe()))
        );

        Assert.True(
            staleEntries.Count == 0,
            "Устаревшие baseline-записи ProjectReference: "
                + string.Join("; ", staleEntries.Select(item => item.Key))
        );
    }

    /// <summary>Проверка имени по грамматике логических разделений.</summary>
    /// <remarks>
    /// <c>MARS.&lt;Project&gt;.&lt;LogicalDivision&gt;[.&lt;Submodule&gt;]</c>.
    /// Обычно Project — один сегмент; <c>Modules.&lt;Name&gt;</c> — допустимый
    /// составной scope. Host — специальная точка композиции, не входящая в
    /// шесть логических разделений. Для legacy-проектов используется
    /// отдельный список <see cref="Pending"/>.
    /// </remarks>
    private static bool Conforms(string name, bool isTest)
    {
        var result = false;

        if (Layerless.Contains(name))
        {
            result = true;
        }
        else if (isTest)
        {
            var isNamedTest =
                name.EndsWith(".Tests", StringComparison.Ordinal)
                && name.Length > "MARS..Tests".Length;
            var isNamedBenchmark =
                name.EndsWith(".Benchmarks", StringComparison.Ordinal)
                && name.Length > "MARS..Benchmarks".Length;

            result =
                name.StartsWith("MARS.", StringComparison.Ordinal)
                && (isNamedTest || isNamedBenchmark);
        }
        else
        {
            var parts = name.Split('.');
            var hasModuleScope =
                parts.Length > 2 && string.Equals(parts[1], "Modules", StringComparison.Ordinal);
            var divisionIndex = hasModuleScope ? 3 : 2;

            var hasValidScope =
                parts.Length > divisionIndex
                && parts[0] == "MARS"
                && parts.All(part => part.Length > 0)
                && parts.Take(divisionIndex).All(part => part.Length > 0);

            var isHost =
                hasValidScope
                && parts.Length == divisionIndex + 1
                && string.Equals(parts[divisionIndex], "Host", StringComparison.Ordinal);

            var hasDivision =
                hasValidScope
                && Divisions.Contains(parts[divisionIndex])
                && (parts.Length == divisionIndex + 1 || parts.Length == divisionIndex + 2);

            var hasValidSubmodule =
                parts.Length == divisionIndex + 1
                || (
                    parts.Length == divisionIndex + 2
                    && !GenericSubmodules.Contains(parts[^1])
                    && !parts.Take(divisionIndex).Contains(parts[^1], StringComparer.Ordinal)
                );

            // Shared-контракты: legacy-division "Contracts" под MARS.Shared, с одним
            // или двумя submodule'ами (получатель + необязательный маркер "Rest").
            var isSharedContractsScope =
                hasValidScope
                && string.Equals(parts[1], "Shared", StringComparison.Ordinal)
                && string.Equals(parts[divisionIndex], "Contracts", StringComparison.Ordinal)
                && parts.Length >= divisionIndex + 1
                && parts.Length <= divisionIndex + 3;

            result = isHost || (hasDivision && hasValidSubmodule) || isSharedContractsScope;
        }

        return result;
    }

    /// <summary>Все проекты репозитория, включая тестовые и <c>MARS.TestKit</c>.</summary>
    /// <remarks>
    /// <c>ClientApp</c> и <c>ClientUi</c> — npm-проекты, <c>.csproj</c> у них нет,
    /// поэтому в список они не попадают сами. <c>bin</c>, <c>obj</c> и
    /// <c>node_modules</c> отсекаются: в них лежат копии чужих проектов.
    /// </remarks>
    private static List<ProjectFile> Projects()
    {
        var root = RepositoryRoot();

        var paths = new[] { "src", "tests" }
            .Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(folder =>
                Directory.EnumerateFiles(folder, "*.csproj", SearchOption.AllDirectories)
            )
            .Where(path => !IsBuildArtifact(path))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        return paths
            .Select(path => new ProjectFile(
                Path.GetFileNameWithoutExtension(path),
                path,
                path.Replace(root + Path.DirectorySeparatorChar, string.Empty).Replace('\\', '/'),
                path.Contains(
                    $"{Path.DirectorySeparatorChar}tests{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal
                )
            ))
            .ToList();
    }

    /// <summary>Каталог, в который не надо заходить при поиске проектов.</summary>
    private static bool IsBuildArtifact(string path) =>
        path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
        || path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
        || path.Contains($"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}");

    /// <summary>Корень репозитория: каталог, где лежит <c>MARS.slnx</c>.</summary>
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MARS.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Не удалось определить корень репозитория.");
    }

    private static List<ProjectDependencyViolation> CollectProjectReferenceViolations()
    {
        var result = new List<ProjectDependencyViolation>();

        foreach (var sourceProject in Projects().Where(project => !project.IsTest))
        {
            var sourceClass = ClassifyProject(sourceProject.Name!);
            if (sourceClass is null)
            {
                continue;
            }

            XDocument document;
            try
            {
                document = XDocument.Load(sourceProject.Path);
            }
            catch
            {
                continue;
            }

            foreach (var reference in document.Descendants("ProjectReference"))
            {
                var include = reference.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(include))
                {
                    continue;
                }

                var targetName = Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));
                if (string.IsNullOrWhiteSpace(targetName))
                {
                    continue;
                }

                var targetClass = ClassifyProject(targetName);
                if (targetClass is null)
                {
                    continue;
                }

                var rule = ForbiddenProjectReferenceRule(
                    sourceProject.Name!,
                    sourceClass,
                    targetName,
                    targetClass
                );
                if (rule is null)
                {
                    continue;
                }

                result.Add(new ProjectDependencyViolation(rule, sourceProject.Name!, targetName));
            }
        }

        return result
            .DistinctBy(item => item.Key, StringComparer.Ordinal)
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .ToList();
    }

    private static string? ForbiddenProjectReferenceRule(
        string sourceName,
        string sourceClass,
        string targetName,
        string targetClass
    )
    {
        if (string.Equals(sourceClass, "SharedKernel", StringComparison.Ordinal))
        {
            return "SharedKernel->Any";
        }

        if (
            string.Equals(sourceClass, "Models", StringComparison.Ordinal)
            && System.Text.RegularExpressions.Regex.IsMatch(
                sourceName,
                @"^MARS\..+\.Models$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant
            )
        )
        {
            if (targetClass is "Models" or "SharedKernel")
            {
                return null;
            }

            return "Models->Any";
        }

        if (string.Equals(sourceClass, "Domain", StringComparison.Ordinal))
        {
            if (string.Equals(targetClass, "SharedContracts", StringComparison.Ordinal))
            {
                return "Domain->SharedContracts";
            }

            if (string.Equals(targetClass, "Models", StringComparison.Ordinal))
            {
                return "Domain->Models";
            }

            if (
                targetClass
                is "Application"
                    or "Infrastructure"
                    or "Api"
                    or "Presentation"
                    or "Host"
                    or "Extensions"
                    or "Models"
            )
            {
                return "Domain->Outer";
            }
        }

        if (string.Equals(sourceClass, "Application", StringComparison.Ordinal))
        {
            if (targetClass is "Infrastructure" or "Presentation" or "Api" or "Host")
            {
                return $"Application->{targetClass}";
            }
        }

        if (string.Equals(sourceClass, "Api", StringComparison.Ordinal))
        {
            if (string.Equals(targetClass, "Infrastructure", StringComparison.Ordinal))
            {
                return "Api->Infrastructure";
            }

            if (string.Equals(targetClass, "Presentation", StringComparison.Ordinal))
            {
                return "Api->Presentation";
            }

            if (string.Equals(targetClass, "Host", StringComparison.Ordinal))
            {
                return "Api->Host";
            }
        }

        if (string.Equals(sourceClass, "Presentation", StringComparison.Ordinal))
        {
            if (string.Equals(targetClass, "Infrastructure", StringComparison.Ordinal))
            {
                return "Presentation->Infrastructure";
            }

            if (targetClass is "Api" or "Host")
            {
                return $"Presentation->{targetClass}";
            }
        }

        if (string.Equals(sourceClass, "Infrastructure", StringComparison.Ordinal))
        {
            if (targetClass is "Api" or "Presentation" or "Host")
            {
                return $"Infrastructure->{targetClass}";
            }
        }

        if (string.Equals(sourceClass, "SharedContracts", StringComparison.Ordinal))
        {
            if (
                targetClass
                is "Application"
                    or "Api"
                    or "Infrastructure"
                    or "Presentation"
                    or "Host"
                    or "Extensions"
            )
            {
                return $"SharedContracts->{targetClass}";
            }
        }

        return null;
    }

    private static string? ClassifyProject(string name)
    {
        if (string.Equals(name, "MARS.Gateway", StringComparison.Ordinal))
        {
            return "Host";
        }

        if (name.EndsWith(".Tests", StringComparison.Ordinal))
        {
            return "Test";
        }

        if (string.Equals(name, "MARS.TestKit", StringComparison.Ordinal))
        {
            return "TestKit";
        }

        if (string.Equals(name, "MARS.Shared.Kernel", StringComparison.Ordinal))
        {
            return "SharedKernel";
        }

        if (name.StartsWith("MARS.Shared.Contracts", StringComparison.Ordinal))
        {
            return "SharedContracts";
        }

        var parts = name.Split('.');
        if (parts.Length < 3 || parts[0] != "MARS")
        {
            return null;
        }

        var hasModuleScope =
            parts.Length > 3 && string.Equals(parts[1], "Modules", StringComparison.Ordinal);
        var divisionIndex = hasModuleScope ? 3 : 2;
        if (parts.Length <= divisionIndex)
        {
            return null;
        }

        var division = parts[divisionIndex];
        return division switch
        {
            "Domain" => "Domain",
            "Api" => "Api",
            "Models" => "Models",
            "Application" => "Application",
            "Infrastructure" => "Infrastructure",
            "Presentation" => "Presentation",
            "Extensions" => "Extensions",
            "Host" => "Host",
            _ => null,
        };
    }

    private static string GetProjectDependencyBaselinePath() =>
        Path.Combine(
            RepositoryRoot(),
            "tests",
            "MARS.Gateway.Tests",
            "ProjectDependencyBaseline.json"
        );

    private static List<ProjectDependencyBaselineEntry> LoadProjectDependencyBaseline()
    {
        var path = GetProjectDependencyBaselinePath();
        if (!File.Exists(path))
        {
            return new List<ProjectDependencyBaselineEntry>();
        }

        var json = File.ReadAllText(path, Encoding.UTF8);
        return JsonSerializer.Deserialize<List<ProjectDependencyBaselineEntry>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            ) ?? new List<ProjectDependencyBaselineEntry>();
    }

    private static void WriteProjectDependencyBaseline(
        string? baselinePath,
        List<ProjectDependencyViolation> violations
    )
    {
        var path = baselinePath ?? GetProjectDependencyBaselinePath();
        var entries = violations
            .Select(item => new ProjectDependencyBaselineEntry(item.Rule, item.Source, item.Target))
            .Distinct()
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .ToList();
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true })
                + Environment.NewLine,
            new UTF8Encoding(false)
        );
    }

    /// <summary>Найденный файл проекта и его положение в дереве.</summary>
    private sealed record ProjectFile(string Name, string Path, string DisplayPath, bool IsTest);

    private sealed record ProjectDependencyViolation(string Rule, string Source, string Target)
    {
        public string Key => $"{Rule}|{Source}|{Target}";

        public string Describe() => $"{Rule}: {Source} -> {Target}";
    }

    private sealed record ProjectDependencyBaselineEntry(string Rule, string Source, string Target)
    {
        public string Key => $"{Rule}|{Source}|{Target}";
    }
}
