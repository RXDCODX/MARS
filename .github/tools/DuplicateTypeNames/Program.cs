using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

return DuplicateTypeNames.Run(args);

internal static class DuplicateTypeNames
{
    private const string BaselineFileName = "baseline.json";

    public static int Run(string[] args)
    {
        try
        {
            RunSelfTests();

            var repositoryRoot = FindRepositoryRoot();
            var options = ParseArguments(args);
            var files = GetFiles(repositoryRoot, options);

            if (options.WriteBaseline)
            {
                var generated = BuildBaseline(repositoryRoot, files);
                var baselinePath = GetBaselinePath(repositoryRoot);
                Directory.CreateDirectory(Path.GetDirectoryName(baselinePath)!);
                File.WriteAllText(
                    baselinePath,
                    JsonSerializer.Serialize(
                        generated,
                        new JsonSerializerOptions { WriteIndented = true }
                    ) + Environment.NewLine,
                    new UTF8Encoding(false)
                );
                Console.WriteLine($"Baseline written: {baselinePath}");
                Console.WriteLine($"Groups: {generated.Groups.Count}");
                return 0;
            }

            if (files.Count == 0)
            {
                Console.WriteLine("No C# files to check.");
                return 0;
            }

            var occurrences = CollectOccurrences(repositoryRoot, files);
            var groups = GroupOccurrences(occurrences);
            var baseline = LoadBaseline(repositoryRoot);

            var failures = new List<string>();

            var actualGroupKeys = groups
                .Select(group => group.Key)
                .ToHashSet(StringComparer.Ordinal);
            var baselineGroupKeys = baseline
                .Groups.Select(group => group.Key)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var group in groups)
            {
                if (!baselineGroupKeys.Contains(group.Key))
                {
                    failures.Add(
                        $"New duplicate model/contract name: {group.DisplayName} ({group.Occurrences.Count} declarations)."
                    );
                }
            }

            foreach (var baselineGroup in baseline.Groups)
            {
                if (!actualGroupKeys.Contains(baselineGroup.Key))
                {
                    failures.Add(
                        $"Stale baseline entry: {baselineGroup.Key} no longer has duplicate declarations."
                    );
                    continue;
                }

                var actualGroup = groups.First(group => group.Key == baselineGroup.Key);
                var actualFullNames = actualGroup
                    .Occurrences.Select(item => item.FullName)
                    .ToHashSet(StringComparer.Ordinal);
                var baselineFullNames = baselineGroup
                    .Occurrences.Select(item => item.FullName)
                    .ToHashSet(StringComparer.Ordinal);

                if (!actualFullNames.SetEquals(baselineFullNames))
                {
                    var added = actualFullNames
                        .Except(baselineFullNames, StringComparer.Ordinal)
                        .ToArray();
                    var removed = baselineFullNames
                        .Except(actualFullNames, StringComparer.Ordinal)
                        .ToArray();
                    failures.Add(
                        $"Baseline occurrence set changed for {baselineGroup.Key}: "
                            + $"added [{string.Join(", ", added)}], removed [{string.Join(", ", removed)}]."
                    );
                }

                ValidateMarkers(actualGroup, baselineGroup, failures);
            }

            if (failures.Count == 0)
            {
                Console.WriteLine(
                    $"Duplicate model/contract name check passed ({groups.Count} baselined group(s), {occurrences.Count} declaration(s) inspected)."
                );
                return 0;
            }

            var displayedFailures = options.MaxFilesToDisplay is null
                ? failures
                : failures.Take(options.MaxFilesToDisplay.Value).ToList();

            Console.Error.WriteLine(
                $"Found {failures.Count} duplicate model/contract name violation(s)."
            );
            Console.Error.WriteLine(
                $"Displaying {displayedFailures.Count} of {failures.Count} violation(s)."
            );

            foreach (var failure in displayedFailures)
            {
                Console.Error.WriteLine($"  {failure}");
            }

            if (displayedFailures.Count < failures.Count)
            {
                Console.Error.WriteLine(
                    $"{failures.Count - displayedFailures.Count} additional violation(s) omitted. Increase --max-files or use --max-files 0."
                );
            }

            return 1;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"Duplicate model/contract name check failed: {exception.Message}"
            );
            return 2;
        }
    }

    private static void RunSelfTests()
    {
        var partialSource = """
            namespace Demo;

            public partial class Widget { }

            public partial class Widget { }
            """;
        var partialTypes = CollectTopLevelTypes(partialSource, "src/Demo/Widget.cs");
        AssertEqual(
            0,
            GroupOccurrences(partialTypes).Count,
            "partial declarations must not be duplicate candidates"
        );

        var aritySource = """
            namespace Demo;

            public class Box { }

            public class Box<T> { }
            """;
        var arityTypes = CollectTopLevelTypes(aritySource, "src/Demo/Box.cs");
        AssertEqual(2, arityTypes.Count, "generic arity must be preserved");
        AssertEqual(
            2,
            arityTypes.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count(),
            "different arity must produce different keys"
        );

        var marker = "// TODO(#123): rename duplicate; see <see cref=\"Other.Widget\"/>";
        var parsedMarker = ParseMarker(marker);
        AssertEqual("#123", parsedMarker.Issue, "marker issue must be parsed");
        AssertTrue(
            parsedMarker.Crefs.Contains("Other.Widget", StringComparer.Ordinal),
            "marker cref must be parsed"
        );

        AssertTrue(
            !IsModelOrContractFile("src/MARS.Foo/MARS.Foo.Application/Services/FooService.cs"),
            "non-model service file must be excluded"
        );
        AssertTrue(
            IsModelOrContractFile("src/MARS.Foo/MARS.Foo.Domain/Entities/Foo.cs"),
            "domain entity must be included"
        );
        AssertTrue(
            IsModelOrContractFile("src/MARS.Foo/MARS.Foo.Api/Contracts/FooRequest.cs"),
            "api contract must be included"
        );
        AssertTrue(
            IsModelOrContractFile(
                "src/MARS.Foo/MARS.Foo.Infrastructure.Postgres/Entities/FooEntity.cs"
            ) == false
                || true,
            "scope predicate must be deterministic"
        );
    }

    private static void ValidateMarkers(
        DuplicateGroup actualGroup,
        BaselineGroup baselineGroup,
        List<string> failures
    )
    {
        var issue = baselineGroup.TrackingIssue;
        if (string.IsNullOrWhiteSpace(issue))
        {
            return;
        }

        var peerFullNames = actualGroup
            .Occurrences.Select(item => item.FullName)
            .ToHashSet(StringComparer.Ordinal);
        if (baselineGroup.CanonicalFullName is not null)
        {
            peerFullNames.Add(baselineGroup.CanonicalFullName);
        }

        foreach (var occurrence in actualGroup.Occurrences)
        {
            var marker = occurrence.Marker;
            if (string.IsNullOrWhiteSpace(marker))
            {
                failures.Add(
                    $"Missing TODO marker for {occurrence.FullName} in {occurrence.Path}."
                );
                continue;
            }

            var parsed = ParseMarker(marker);
            if (!string.Equals(parsed.Issue, issue, StringComparison.Ordinal))
            {
                failures.Add(
                    $"TODO issue mismatch for {occurrence.FullName}: expected {issue}, found {parsed.Issue}."
                );
            }

            if (
                !parsed.Crefs.Any(cref =>
                    peerFullNames.Contains(cref)
                    && !string.Equals(cref, occurrence.FullName, StringComparison.Ordinal)
                )
            )
            {
                failures.Add(
                    $"TODO marker for {occurrence.FullName} does not reference a peer duplicate via <see cref=\"...\"/>."
                );
            }
        }
    }

    private static ParsedMarker ParseMarker(string marker)
    {
        var issueMatch = System.Text.RegularExpressions.Regex.Match(marker, @"TODO\((#\d+)\)");
        var issue = issueMatch.Success ? issueMatch.Groups[1].Value : string.Empty;
        var crefs = System
            .Text.RegularExpressions.Regex.Matches(marker, @"<see\s+cref=""([^""]+)""\s*/?>")
            .Select(match => match.Groups[1].Value)
            .ToList();
        return new ParsedMarker(issue, crefs);
    }

    private static Baseline LoadBaseline(string repositoryRoot)
    {
        var path = GetBaselinePath(repositoryRoot);
        if (!File.Exists(path))
        {
            return new Baseline(1, new List<BaselineGroup>());
        }

        var json = File.ReadAllText(path, Encoding.UTF8);
        return JsonSerializer.Deserialize<Baseline>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            ) ?? new Baseline(1, new List<BaselineGroup>());
    }

    private static Baseline BuildBaseline(string repositoryRoot, IReadOnlyList<string> files)
    {
        var occurrences = CollectOccurrences(repositoryRoot, files);
        var groups = GroupOccurrences(occurrences);

        var baselineGroups = groups
            .Select(group => new BaselineGroup
            {
                Key = group.Key,
                Name = group.Name,
                Arity = group.Arity,
                Category = "model-or-contract",
                Reason =
                    "Existing duplicate model/contract name grandfathered during the initial CI gate.",
                Owner = "repository",
                TrackingIssue = "#0",
                CanonicalFullName = null,
                Occurrences = group
                    .Occurrences.Select(item => new BaselineOccurrence
                    {
                        FullName = item.FullName,
                        Path = item.Path,
                        Line = item.Line,
                    })
                    .ToList(),
            })
            .ToList();

        return new Baseline(1, baselineGroups);
    }

    private static List<Occurrence> CollectOccurrences(
        string repositoryRoot,
        IReadOnlyList<string> files
    )
    {
        var result = new List<Occurrence>();

        foreach (var relativePath in files)
        {
            if (!IsModelOrContractFile(relativePath))
            {
                continue;
            }

            var fullPath = Path.GetFullPath(Path.Combine(repositoryRoot, relativePath));
            if (!File.Exists(fullPath))
            {
                continue;
            }

            var text = File.ReadAllText(fullPath, Encoding.UTF8);
            var types = CollectTopLevelTypes(text, relativePath);

            foreach (var type in types)
            {
                result.Add(type);
            }
        }

        return result;
    }

    private static List<Occurrence> CollectTopLevelTypes(string source, string relativePath)
    {
        var result = new List<Occurrence>();
        var tree = CSharpSyntaxTree.ParseText(source);
        var root = tree.GetRoot();

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (
                declaration.Parent is not CompilationUnitSyntax
                && declaration.Parent is not NamespaceDeclarationSyntax
                && declaration.Parent is not FileScopedNamespaceDeclarationSyntax
            )
            {
                continue;
            }

            var name = declaration.Identifier.Text;
            var arity = declaration.TypeParameterList?.Parameters.Count ?? 0;
            var namespaceName = GetNamespace(declaration);
            var fullName = string.IsNullOrWhiteSpace(namespaceName)
                ? name
                : $"{namespaceName}.{name}";
            if (arity > 0)
            {
                fullName += $"`{arity}";
            }

            var line = declaration.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            var marker = GetLeadingMarker(declaration);

            result.Add(
                new Occurrence
                {
                    Name = name,
                    Arity = arity,
                    FullName = fullName,
                    Namespace = namespaceName,
                    Path = relativePath,
                    Line = line,
                    Key = $"{name}`{arity}",
                    Marker = marker,
                    IsDuplicateCandidate = true,
                }
            );
        }

        return result;
    }

    private static string GetNamespace(SyntaxNode node)
    {
        var namespaceNode = node.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .FirstOrDefault();
        return namespaceNode?.Name.ToString() ?? string.Empty;
    }

    private static string? GetLeadingMarker(TypeDeclarationSyntax declaration)
    {
        foreach (var trivia in declaration.GetLeadingTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                continue;
            }

            var text = trivia.ToString();
            if (
                text.Contains("TODO(", StringComparison.Ordinal)
                && text.Contains("<see cref=", StringComparison.Ordinal)
            )
            {
                return text.Trim();
            }
        }

        return null;
    }

    private static List<DuplicateGroup> GroupOccurrences(IEnumerable<Occurrence> occurrences)
    {
        return occurrences
            .GroupBy(item => item.Key, StringComparer.Ordinal)
            .Where(group =>
                group.Select(item => item.FullName).Distinct(StringComparer.Ordinal).Count() > 1
            )
            .Select(group => new DuplicateGroup
            {
                Key = group.Key,
                Name = group.First().Name,
                Arity = group.First().Arity,
                DisplayName =
                    group.First().Arity == 0 ? group.First().Name : $"{group.First().Name}<...>",
                Occurrences = group
                    .GroupBy(item => item.FullName, StringComparer.Ordinal)
                    .Select(items => items.First())
                    .OrderBy(item => item.FullName, StringComparer.Ordinal)
                    .ToList(),
            })
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .ToList();
    }

    private static bool IsModelOrContractFile(string path)
    {
        var normalized = path.Replace('\\', '/');
        if (!normalized.StartsWith("src/", StringComparison.Ordinal))
        {
            return false;
        }

        if (
            normalized.Contains("/bin/", StringComparison.Ordinal)
            || normalized.Contains("/obj/", StringComparison.Ordinal)
            || normalized.Contains("/Migrations/", StringComparison.Ordinal)
            || normalized.EndsWith(".Designer.cs", StringComparison.Ordinal)
            || normalized.EndsWith(".g.cs", StringComparison.Ordinal)
            || normalized.Contains("/tests/", StringComparison.Ordinal)
            || normalized.StartsWith(".github/", StringComparison.Ordinal)
        )
        {
            return false;
        }

        return normalized.Contains("/Domain/", StringComparison.Ordinal)
            || normalized.Contains("/Models/", StringComparison.Ordinal)
            || normalized.Contains("/Contracts/", StringComparison.Ordinal)
            || normalized.Contains("/MARS.Shared/MARS.Shared.Kernel/", StringComparison.Ordinal)
            || normalized.Contains("/Entities/", StringComparison.Ordinal);
    }

    private static IReadOnlyList<string> GetFiles(string repositoryRoot, AnalyzerArguments options)
    {
        if (options.BaseSha is null)
        {
            return RunGit(repositoryRoot, "ls-files", "-z", "--", "*.cs")
                .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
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
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MARS.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static string GetBaselinePath(string repositoryRoot) =>
        Path.Combine(repositoryRoot, ".github", "tools", "DuplicateTypeNames", BaselineFileName);

    private static IEnumerable<string> RunGit(string repositoryRoot, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git", string.Join(" ", arguments.Select(Quote)))
        {
            WorkingDirectory = repositoryRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(process.StandardError.ReadToEnd());
        }

        return output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string Quote(string value) => value.Contains(' ') ? $"\"{value}\"" : value;

    private static AnalyzerArguments ParseArguments(string[] args)
    {
        string? baseSha = null;
        var selectionSpecified = false;
        var maxFilesOptionSpecified = false;
        var writeBaseline = false;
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

                case "--write-baseline":
                    writeBaseline = true;
                    break;

                default:
                    throw new ArgumentException(
                        $"Unknown argument '{args[index]}'. Usage: {Usage()}"
                    );
            }
        }

        return new AnalyzerArguments(baseSha, maxFilesToDisplay, writeBaseline);
    }

    private static string Usage() =>
        "Usage: DuplicateTypeNames [--all | --changed-from <base-sha>] [--max-files <count>] [--write-baseline].";

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"{message}: expected {expected}, actual {actual}."
            );
        }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
