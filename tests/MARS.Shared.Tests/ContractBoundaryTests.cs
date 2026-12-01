using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MARS.Shared.Tests;

public class ContractBoundaryTests
{
    [Fact]
    public void SharedContracts_DoNotExposeDomainEntities()
    {
        var actual = CollectDomainLeaks();
        VerifyBoundaryLeaks("SharedContract->Domain", actual);
    }

    [Fact]
    public void GrpcFacades_DoNotExposeGeneratedOrDomainTypes()
    {
        var actual = CollectFacadeLeaks();
        VerifyBoundaryLeaks("Facade->GeneratedOrDomain", actual);
    }

    private static void VerifyBoundaryLeaks(string rule, List<BoundaryLeak> actual)
    {
        var baseline = LoadBoundaryBaseline();
        var expectedForRule = baseline.Where(item => item.Rule == rule).ToList();

        if (
            string.Equals(
                Environment.GetEnvironmentVariable("UPDATE_CONTRACT_BOUNDARY_BASELINE"),
                "1",
                StringComparison.Ordinal
            )
        )
        {
            var merged = baseline
                .Where(item => item.Rule != rule)
                .Concat(
                    actual.Select(item => new BoundaryLeakBaseline(
                        item.Rule,
                        item.DeclaringType,
                        item.Member,
                        item.LeakedType
                    ))
                )
                .OrderBy(item => item.Key, StringComparer.Ordinal)
                .ToList();
            File.WriteAllText(
                GetBoundaryBaselinePath(),
                JsonSerializer.Serialize(merged, new JsonSerializerOptions { WriteIndented = true })
                    + Environment.NewLine
            );
            return;
        }

        var actualKeys = actual.Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        var expectedKeys = expectedForRule
            .Select(item => item.Key)
            .ToHashSet(StringComparer.Ordinal);

        var newLeaks = actual.Where(item => !expectedKeys.Contains(item.Key)).ToList();
        var staleEntries = expectedForRule.Where(item => !actualKeys.Contains(item.Key)).ToList();

        Assert.True(
            newLeaks.Count == 0,
            "New contract boundary leak(s): "
                + string.Join("; ", newLeaks.Select(item => item.Describe()))
        );

        Assert.True(
            staleEntries.Count == 0,
            "Stale contract boundary baseline entry/entries: "
                + string.Join("; ", staleEntries.Select(item => item.Key))
        );
    }

    private static List<BoundaryLeak> CollectDomainLeaks()
    {
        var result = new List<BoundaryLeak>();
        var assemblies = new[]
        {
            "MARS.Shared.Contracts",
            "MARS.Shared.Contracts.Alerts",
            "MARS.Shared.Contracts.Scoreboard",
            "MARS.Shared.Contracts.SoundRequest",
            "MARS.Shared.Contracts.Twitch.Rest",
            "MARS.WaifuGacha.Models",
        };

        foreach (var assemblyName in assemblies)
        {
            Assembly assembly;
            try
            {
                assembly = Assembly.Load(assemblyName);
            }
            catch
            {
                continue;
            }

            foreach (var type in assembly.GetExportedTypes())
            {
                foreach (
                    var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                )
                {
                    foreach (
                        var leakedType in FindLeakedTypes(
                            property.PropertyType,
                            new HashSet<Type>()
                        )
                    )
                    {
                        if (
                            leakedType.FullName?.Contains(".Domain.", StringComparison.Ordinal)
                            == true
                        )
                        {
                            result.Add(
                                new BoundaryLeak(
                                    "SharedContract->Domain",
                                    type.FullName ?? type.Name,
                                    property.Name,
                                    leakedType.FullName!
                                )
                            );
                        }
                    }
                }

                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    foreach (
                        var leakedType in FindLeakedTypes(field.FieldType, new HashSet<Type>())
                    )
                    {
                        if (
                            leakedType.FullName?.Contains(".Domain.", StringComparison.Ordinal)
                            == true
                        )
                        {
                            result.Add(
                                new BoundaryLeak(
                                    "SharedContract->Domain",
                                    type.FullName ?? type.Name,
                                    field.Name,
                                    leakedType.FullName!
                                )
                            );
                        }
                    }
                }
            }
        }

        return result
            .DistinctBy(item => item.Key, StringComparer.Ordinal)
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .ToList();
    }

    private static List<BoundaryLeak> CollectFacadeLeaks()
    {
        var result = new List<BoundaryLeak>();
        Assembly assembly;
        try
        {
            assembly = Assembly.Load("MARS.Platform.Infrastructure.Grpc");
        }
        catch
        {
            return result;
        }

        foreach (var type in assembly.GetExportedTypes())
        {
            if (!type.IsInterface)
            {
                continue;
            }

            if (
                !string.Equals(type.Name, "IMarsGrpcClient", StringComparison.Ordinal)
                && !type.Name.EndsWith("Api", StringComparison.Ordinal)
            )
            {
                continue;
            }

            foreach (var method in type.GetMethods())
            {
                foreach (var leakedType in FindLeakedTypes(method.ReturnType, new HashSet<Type>()))
                {
                    if (IsBoundaryLeak(leakedType))
                    {
                        result.Add(
                            new BoundaryLeak(
                                "Facade->GeneratedOrDomain",
                                type.FullName ?? type.Name,
                                method.Name,
                                leakedType.FullName!
                            )
                        );
                    }
                }

                foreach (var parameter in method.GetParameters())
                {
                    foreach (
                        var leakedType in FindLeakedTypes(
                            parameter.ParameterType,
                            new HashSet<Type>()
                        )
                    )
                    {
                        if (IsBoundaryLeak(leakedType))
                        {
                            result.Add(
                                new BoundaryLeak(
                                    "Facade->GeneratedOrDomain",
                                    type.FullName ?? type.Name,
                                    method.Name,
                                    leakedType.FullName!
                                )
                            );
                        }
                    }
                }
            }
        }

        return result
            .DistinctBy(item => item.Key, StringComparer.Ordinal)
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .ToList();
    }

    private static bool IsBoundaryLeak(Type type) =>
        type.FullName?.Contains(".Domain.", StringComparison.Ordinal) == true
        || type.FullName?.Contains(".Control.", StringComparison.Ordinal) == true;

    private static IEnumerable<Type> FindLeakedTypes(Type type, HashSet<Type> visited)
    {
        if (type is null || type == typeof(void) || type == typeof(string))
        {
            yield break;
        }

        if (type.IsGenericParameter)
        {
            yield break;
        }

        if (!visited.Add(type))
        {
            yield break;
        }

        if (IsBoundaryLeak(type))
        {
            yield return type;
        }

        if (type.IsArray)
        {
            foreach (var leaked in FindLeakedTypes(type.GetElementType()!, visited))
            {
                yield return leaked;
            }

            yield break;
        }

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                foreach (var leaked in FindLeakedTypes(argument, visited))
                {
                    yield return leaked;
                }
            }
        }
    }

    private static string GetBoundaryBaselinePath() =>
        Path.Combine(
            RepositoryRoot(),
            "tests",
            "MARS.Shared.Tests",
            "ContractBoundaryBaseline.json"
        );

    private static List<BoundaryLeakBaseline> LoadBoundaryBaseline()
    {
        var path = GetBoundaryBaselinePath();
        if (!File.Exists(path))
        {
            return new List<BoundaryLeakBaseline>();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<List<BoundaryLeakBaseline>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            ) ?? new List<BoundaryLeakBaseline>();
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MARS.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static string NormalizeLeakedType(string leakedType) =>
        System.Text.RegularExpressions.Regex.Replace(
            leakedType,
            @"Version=\d+\.\d+\.\d+\.\d+",
            "Version=*"
        );

    private sealed record BoundaryLeak(
        string Rule,
        string DeclaringType,
        string Member,
        string LeakedType
    )
    {
        public string Key => $"{Rule}|{DeclaringType}|{Member}|{NormalizeLeakedType(LeakedType)}";

        public string Describe() => $"{Key}";
    }

    private sealed record BoundaryLeakBaseline(
        string Rule,
        string DeclaringType,
        string Member,
        string LeakedType
    )
    {
        public string Key => $"{Rule}|{DeclaringType}|{Member}|{NormalizeLeakedType(LeakedType)}";
    }
}
