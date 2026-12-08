using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace MARS.Twitch.Infrastructure.Data.DesignTime;

[ExcludeFromCodeCoverage]
internal sealed class FileScopedCSharpMigrationsGenerator : CSharpMigrationsGenerator
{
    public FileScopedCSharpMigrationsGenerator(
        MigrationsCodeGeneratorDependencies dependencies,
        CSharpMigrationsGeneratorDependencies csharpDependencies
    )
        : base(dependencies, csharpDependencies) { }

    public override string GenerateMigration(
        string? migrationNamespace,
        string migrationName,
        IReadOnlyList<MigrationOperation> upOperations,
        IReadOnlyList<MigrationOperation> downOperations
    ) =>
        ToFileScopedNamespace(
            base.GenerateMigration(migrationNamespace, migrationName, upOperations, downOperations)
        );

    public override string GenerateMetadata(
        string? migrationNamespace,
        Type contextType,
        string migrationName,
        string migrationId,
        IModel targetModel
    ) =>
        ToFileScopedNamespace(
            base.GenerateMetadata(
                migrationNamespace,
                contextType,
                migrationName,
                migrationId,
                targetModel
            )
        );

    public override string GenerateSnapshot(
        string? modelSnapshotNamespace,
        Type contextType,
        string modelSnapshotName,
        IModel model,
        string? latestMigrationId = null
    ) =>
        ToFileScopedNamespace(
            base.GenerateSnapshot(
                modelSnapshotNamespace,
                contextType,
                modelSnapshotName,
                model,
                latestMigrationId
            )
        );

    internal static string ToFileScopedNamespace(string generatedCode)
    {
        var lineEnding = generatedCode.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = generatedCode.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        var namespaceLineIndex = Array.FindIndex(
            lines,
            line => line.StartsWith("namespace ", StringComparison.Ordinal)
        );
        if (
            namespaceLineIndex < 0
            || namespaceLineIndex + 1 >= lines.Length
            || lines[namespaceLineIndex + 1] != "{"
        )
        {
            return generatedCode;
        }

        var namespaceClosingBraceIndex = Array.FindLastIndex(lines, line => line == "}");
        if (namespaceClosingBraceIndex <= namespaceLineIndex + 1)
        {
            return generatedCode;
        }

        var convertedLines = new List<string>(lines.Length - 1);
        convertedLines.AddRange(lines[..namespaceLineIndex]);
        convertedLines.Add(lines[namespaceLineIndex] + ";");
        convertedLines.Add(string.Empty);

        for (
            var lineIndex = namespaceLineIndex + 2;
            lineIndex < namespaceClosingBraceIndex;
            lineIndex++
        )
        {
            var line = lines[lineIndex];
            convertedLines.Add(
                line.StartsWith("    ", StringComparison.Ordinal) ? line[4..] : line
            );
        }

        convertedLines.AddRange(lines[(namespaceClosingBraceIndex + 1)..]);

        return string.Join(lineEnding, convertedLines);
    }
}
