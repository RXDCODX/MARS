using System.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

return ConstantsConformance.Run(args);

/// <summary>
/// Проверяет, что общие константы живут только в MARS.Shared.Constants.
/// </summary>
/// <remarks>
/// <para>
/// Правило архитектуры: любой <c>public</c>/<c>internal</c> <c>const</c> и любой
/// <c>public</c>/<c>internal</c> <c>static readonly</c> в <c>src</c> обязан
/// находиться в проекте <c>MARS.Shared.Constants</c>. Копия в сервисе рядом с
/// местом использования живёт до первого расхождения: значение правят в одном
/// месте, а читают из другого.
/// </para>
/// <para>
/// Исключение для <c>static readonly</c> одно: объекты, которые являются
/// инфраструктурой времени выполнения, а не общим неизменяемым значением
/// (метрики, <c>ActivitySource</c>, <c>Regex</c>, кэши и коллекции,
/// <c>JsonSerializerOptions</c>). Их нельзя вынести без создания зависимости
/// сборки констант от чужих пакетов, и владелец у них осмысленный.
/// </para>
/// </remarks>
internal static class ConstantsConformance
{
    /// <summary>Каталог проекта констант: его файлы правилом не проверяются.</summary>
    private const string ConstantsProjectDirectory = "src/MARS.Shared/MARS.Shared.Constants/";

    /// <summary>
    /// Типы <c>static readonly</c>, которые остаются у владельца: это
    /// инфраструктура времени выполнения, а не общее неизменяемое значение.
    /// </summary>
    private static readonly HashSet<string> ExemptStaticReadonlyTypeNames =
        new(StringComparer.Ordinal)
        {
            "Regex",
            "JsonSerializerOptions",
            "ActivitySource",
            "Meter",
            "Counter",
            "Histogram",
            "UpDownCounter",
            "ObservableCounter",
            "ObservableUpDownCounter",
            "ObservableGauge",
            "ConcurrentDictionary",
            "Dictionary",
            "HashSet",
            "List",
            "IReadOnlySet",
            "IReadOnlyDictionary",
            "IReadOnlyList",
            "ImmutableArray",
            "ImmutableDictionary",
        };

    /// <summary>
    /// Начала инициализаторов <c>static readonly</c>, которые остаются у
    /// владельца: по ним видно, что создаётся объект инфраструктуры, даже если
    /// тип объявлен через интерфейс или var-подобный псевдоним.
    /// </summary>
    private static readonly string[] ExemptInitializerPrefixes =
    [
        "Meter.Create",
        "new Regex(",
        "new JsonSerializerOptions",
        "new ActivitySource(",
        "new ConcurrentDictionary",
        "new Dictionary",
        "new HashSet",
        "new List<",
        "new Meter(",
    ];

    public static int Run(string[] args)
    {
        try
        {
            RunSelfTests();

            var repositoryRoot = FindRepositoryRoot();
            var options = ParseArguments(args);
            var files = GetFiles(repositoryRoot, options);

            if (files.Count == 0)
            {
                Console.WriteLine("No C# files to check.");
                return 0;
            }

            var violations = new List<string>();

            foreach (var relativePath in files)
            {
                if (IsConstantsProjectFile(relativePath))
                {
                    continue;
                }

                var fullPath = Path.GetFullPath(Path.Combine(repositoryRoot, relativePath));

                if (!File.Exists(fullPath))
                {
                    continue;
                }

                violations.AddRange(FindViolations(relativePath, File.ReadAllText(fullPath)));
            }

            if (violations.Count == 0)
            {
                Console.WriteLine(
                    $"Constants conformance check passed ({files.Count} C# file(s) inspected)."
                );
                return 0;
            }

            var displayed = violations;

            if (options.MaxFilesToDisplay is int limit && limit < displayed.Count)
            {
                displayed = violations.Take(limit).ToList();
            }

            Console.Error.WriteLine(
                $"Found {violations.Count} constant conformance violation(s)."
            );
            Console.Error.WriteLine($"Displaying {displayed.Count} of {violations.Count}.");

            foreach (var violation in displayed)
            {
                Console.Error.WriteLine($"  {violation}");
            }

            if (displayed.Count < violations.Count)
            {
                Console.Error.WriteLine(
                    $"\n{violations.Count - displayed.Count} additional violation(s) omitted. "
                        + "Increase --max-files or use --max-files 0 to show all."
                );
            }

            Console.Error.WriteLine(
                "\nДержите public/internal const и static readonly с общим неизменяемым значением "
                    + "в MARS.Shared.Constants: private/local const и объекты инфраструктуры "
                    + "(метрики, Regex, коллекции, JsonSerializerOptions) остаются у владельца."
            );

            return 1;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Constant conformance check failed: {exception.Message}");
            return 2;
        }
    }

    /// <summary>
    /// Нарушения одном файле: <c>public</c>/<c>internal</c> <c>const</c> и
    /// <c>static readonly</c>, не попавшие в исключения.
    /// </summary>
    private static IReadOnlyList<string> FindViolations(string path, string source)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var syntaxTree = CSharpSyntaxTree.ParseText(source, parseOptions, path);
        var root = (CompilationUnitSyntax)syntaxTree.GetRoot();
        var violations = new List<string>();

        foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
        {
            var accessibility = GetAccessibility(field.Modifiers);

            if (accessibility is not ("public" or "internal"))
            {
                continue;
            }

            var isConst = field.Modifiers.Any(modifier =>
                modifier.IsKind(SyntaxKind.ConstKeyword)
            );
            var isStatic = field.Modifiers.Any(modifier =>
                modifier.IsKind(SyntaxKind.StaticKeyword)
            );
            var isReadonly = field.Modifiers.Any(modifier =>
                modifier.IsKind(SyntaxKind.ReadOnlyKeyword)
            );

            if (!isConst && !(isStatic && isReadonly))
            {
                continue;
            }

            if (!isConst && IsExemptStaticReadonly(field))
            {
                continue;
            }

            var kind = isConst ? "const" : "static readonly";

            foreach (var variable in field.Declaration.Variables)
            {
                var line =
                    variable.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

                violations.Add(
                    $"{path}:{line}: {accessibility} {kind} "
                        + $"{field.Declaration.Type} {variable.Identifier.Text}"
                );
            }
        }

        return violations;
    }

    /// <summary>Явная доступность поля или private по умолчанию.</summary>
    private static string GetAccessibility(SyntaxTokenList modifiers)
    {
        foreach (var modifier in modifiers)
        {
            if (
                modifier.IsKind(SyntaxKind.PublicKeyword)
                || modifier.IsKind(SyntaxKind.InternalKeyword)
                || modifier.IsKind(SyntaxKind.ProtectedKeyword)
                || modifier.IsKind(SyntaxKind.PrivateKeyword)
                || modifier.IsKind(SyntaxKind.FileKeyword)
            )
            {
                return modifier.Text;
            }
        }

        return "private";
    }

    /// <summary>
    /// Остаётся ли <c>static readonly</c> у владельца: инфраструктура времени
    /// выполнения вместо общего неизменяемого значения.
    /// </summary>
    private static bool IsExemptStaticReadonly(FieldDeclarationSyntax field)
    {
        var typeName = GetSimpleTypeName(field.Declaration.Type);

        if (typeName is not null && ExemptStaticReadonlyTypeNames.Contains(typeName))
        {
            return true;
        }

        return field.Declaration.Variables.All(variable =>
            variable.Initializer is { } initializer
            && ExemptInitializerPrefixes.Any(prefix =>
                initializer.Value.ToString().StartsWith(prefix, StringComparison.Ordinal)
            )
        );
    }

    /// <summary>
    /// Простое имя типа без namespace и generic-аргументов. Для массива
    /// возвращается null: массив неизменяемых значений переносится.
    /// </summary>
    private static string? GetSimpleTypeName(TypeSyntax type) =>
        type switch
        {
            ArrayTypeSyntax => null,
            GenericNameSyntax generic => generic.Identifier.Text,
            IdentifierNameSyntax identifier => identifier.Identifier.Text,
            QualifiedNameSyntax qualified => GetSimpleTypeName(qualified.Right),
            AliasQualifiedNameSyntax alias => GetSimpleTypeName(alias.Name),
            NullableTypeSyntax nullable => GetSimpleTypeName(nullable.ElementType),
            _ => null,
        };

    private static bool IsConstantsProjectFile(string relativePath) =>
        relativePath
            .Replace('\\', '/')
            .StartsWith(ConstantsProjectDirectory, StringComparison.OrdinalIgnoreCase);

    private static AnalyzerArguments ParseArguments(string[] args)
    {
        string? baseSha = null;
        var selectionSpecified = false;
        var maxFilesOptionSpecified = false;
        int? maxFilesToDisplay = null;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--all":
                    if (selectionSpecified)
                    {
                        throw new ArgumentException("Specify only one file selection option.");
                    }

                    selectionSpecified = true;
                    break;

                case "--changed-from":
                    if (selectionSpecified || index + 1 >= args.Length)
                    {
                        throw new ArgumentException(Usage());
                    }

                    selectionSpecified = true;
                    baseSha = args[++index];
                    break;

                case "--max-files":
                    if (maxFilesOptionSpecified || index + 1 >= args.Length)
                    {
                        throw new ArgumentException(
                            "--max-files must be specified once with a non-negative integer."
                        );
                    }

                    if (!int.TryParse(args[++index], out var maxFiles) || maxFiles < 0)
                    {
                        throw new ArgumentException("--max-files must be a non-negative integer.");
                    }

                    maxFilesOptionSpecified = true;
                    maxFilesToDisplay = maxFiles == 0 ? null : maxFiles;
                    break;

                default:
                    throw new ArgumentException(
                        $"Unknown argument '{args[index]}'. Usage: {Usage()}"
                    );
            }
        }

        return new AnalyzerArguments(baseSha, maxFilesToDisplay);
    }

    private static string Usage() =>
        "Usage: ConstantsConformance [--all | --changed-from <base-sha>] "
        + "[--max-files <count>] (0 = unlimited).";

    private static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "MARS.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        current = new DirectoryInfo(Directory.GetCurrentDirectory());

        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "MARS.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not find repository root (MARS.slnx).");
    }

    private static IReadOnlyList<string> GetFiles(string repositoryRoot, AnalyzerArguments options)
    {
        if (options.BaseSha is null)
        {
            return RunGit(repositoryRoot, "ls-files", "-z", "--", "*.cs")
                .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .Where(path => path.StartsWith("src/", StringComparison.OrdinalIgnoreCase))
                .Where(path =>
                    !path.StartsWith(".github/tools/", StringComparison.OrdinalIgnoreCase)
                )
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        var baseSha = options.BaseSha;
        var changedFiles =
            string.IsNullOrWhiteSpace(baseSha) || baseSha.All(c => c == '0')
                ? RunGit(
                    repositoryRoot,
                    "diff-tree",
                    "--root",
                    "--no-commit-id",
                    "--name-only",
                    "-r",
                    "-z",
                    "HEAD",
                    "--",
                    "*.cs"
                )
                : RunGit(
                    repositoryRoot,
                    "diff",
                    "--name-only",
                    "-z",
                    "--diff-filter=ACMR",
                    baseSha,
                    "HEAD",
                    "--",
                    "*.cs"
                );

        return changedFiles
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Where(path => path.StartsWith("src/", StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.StartsWith(".github/tools/", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IEnumerable<string> RunGit(string repositoryRoot, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = repositoryRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            var error = process.StandardError.ReadToEnd();
            throw new InvalidOperationException(
                $"git {string.Join(' ', arguments)} failed: {error}"
            );
        }

        return output
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.Trim())
            .Where(entry => !string.IsNullOrEmpty(entry))
            .ToArray();
    }

    private static void RunSelfTests()
    {
        AssertViolationCount(
            "public const",
            "namespace Sample; public static class A { public const string B = \"b\"; }",
            1
        );
        AssertViolationCount(
            "internal const",
            "namespace Sample; internal static class A { internal const int B = 1; }",
            1
        );
        AssertViolationCount(
            "private and local const are ignored",
            "namespace Sample; internal static class A { private const int P = 1; "
                + "public static int M() { const int L = 2; return L; } }",
            0
        );
        AssertViolationCount(
            "public static readonly TimeSpan",
            "using System; namespace Sample; public static class A { "
                + "public static readonly TimeSpan T = TimeSpan.FromSeconds(1); }",
            1
        );
        AssertViolationCount(
            "array of immutable values",
            "namespace Sample; public static class A { public static readonly int[] V = [1, 2]; }",
            1
        );
        AssertViolationCount(
            "metric is exempt",
            "namespace Sample; public static class A { "
                + "public static readonly Counter<long> C = Meter.CreateCounter<long>(\"c\"); }",
            0
        );
        AssertViolationCount(
            "Regex is exempt",
            "using System.Text.RegularExpressions; namespace Sample; public static class A { "
                + "public static readonly Regex R = new Regex(\"a\"); }",
            0
        );
        AssertViolationCount(
            "collection is exempt",
            "namespace Sample; public static class A { "
                + "public static readonly HashSet<int> S = []; }",
            0
        );
        AssertViolationCount(
            "instance readonly is ignored",
            "namespace Sample; public class A { public readonly int X = 1; }",
            0
        );

        if (!IsConstantsProjectFile("src/MARS.Shared/MARS.Shared.Constants/Twitch/TwitchConstants.cs"))
        {
            throw new InvalidOperationException(
                "Self-test failed: constants project file must be excluded."
            );
        }

        if (IsConstantsProjectFile("src/MARS.Twitch/TwitchConstants.cs"))
        {
            throw new InvalidOperationException(
                "Self-test failed: service file must not be excluded."
            );
        }

        var parsedArguments = ParseArguments(["--all", "--max-files", "3"]);

        if (parsedArguments.BaseSha is not null || parsedArguments.MaxFilesToDisplay != 3)
        {
            throw new InvalidOperationException("Self-test failed: argument parsing.");
        }

        var unlimitedArguments = ParseArguments(["--max-files", "0"]);

        if (unlimitedArguments.MaxFilesToDisplay is not null)
        {
            throw new InvalidOperationException("Self-test failed: unlimited file output.");
        }

        try
        {
            _ = ParseArguments(["--all", "--changed-from", "HEAD"]);
            throw new InvalidOperationException(
                "Self-test failed: selection options must be mutually exclusive."
            );
        }
        catch (ArgumentException)
        {
            // Expected.
        }
    }

    private static void AssertViolationCount(string testName, string source, int expected)
    {
        var actual = FindViolations("Sample.cs", source).Count;

        if (actual != expected)
        {
            throw new InvalidOperationException(
                $"Self-test '{testName}' expected {expected} violation(s), found {actual}."
            );
        }
    }

    private sealed record AnalyzerArguments(string? BaseSha, int? MaxFilesToDisplay);
}
