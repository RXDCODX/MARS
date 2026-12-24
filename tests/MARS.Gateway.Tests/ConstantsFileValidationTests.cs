using System.Diagnostics;
using System.Text;
using Xunit;

namespace MARS.Gateway.Tests;

/// <summary>
/// Валидация <c>.constants</c> из <c>Directory.Build.targets</c>: файл обязан
/// иметь две строки комментария перед каждым ключом, непустые значения без
/// заглушек и уникальные ключи.
/// </summary>
/// <remarks>
/// Проверяется не копия логики, а сам MSBuild-таргет: каждый случай запускает
/// <c>dotnet msbuild -t:ValidateConstantsFile</c> на проекте констант с
/// временным <c>ConstantsFilePath</c>. Так тест поймает и расхождение
/// регулярного выражения, и случайно отключённый таргет.
/// </remarks>
public class ConstantsFileValidationTests
{
    private static readonly string ConstantsProject = ClientUiImageWorkflowTests.FindRepositoryFile(
        "src",
        "MARS.Shared",
        "MARS.Shared.Constants",
        "MARS.Shared.Constants.csproj"
    );

    private const string ValidComment =
        "# Описание константы.\n# Где в C#: нет объявления (используется в compose/скриптах)\n";

    [Fact]
    public void КоммитируемыйФайлКонстантВалиден()
    {
        var path = ClientUiImageWorkflowTests.FindRepositoryFile(".constants");
        var (exitCode, output) = RunValidator(path);

        Assert.True(exitCode == 0, output);
    }

    [Theory]
    [InlineData("BAD_EMPTY=\n", "пустое значение")]
    [InlineData("BAD_PLACEHOLDER=TODO\n", "заглушка")]
    [InlineData("BAD_PLACEHOLDER=<значение>\n", "заглушка")]
    [InlineData("# Описание\nNO_REFERENCE=1\n", "второй строкой комментария")]
    [InlineData("# Описание\n# Где в C#:\nEMPTY_REFERENCE=1\n", "второй строкой комментария")]
    [InlineData("# Где в C#: нет объявления\nNO_DESCRIPTION=1\n", "первой строкой комментария")]
    public void НевалиднаяЗаписьРоняетСборку(string entry, string expectedError)
    {
        var path = WriteFixture(ValidComment + entry);
        var (exitCode, output) = RunValidator(path);

        Assert.True(exitCode != 0, $"Сборка не упала на невалидном .constants:\n{output}");
        Assert.Contains(expectedError, output, StringComparison.Ordinal);
    }

    [Fact]
    public void ДубликатКлючаРоняетСборку()
    {
        var path = WriteFixture(ValidComment + "DUP_KEY=1\n" + ValidComment + "DUP_KEY=2\n");
        var (exitCode, output) = RunValidator(path);

        Assert.True(exitCode != 0, output);
        Assert.Contains("уже объявлен", output, StringComparison.Ordinal);
    }

    private static string WriteFixture(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"mars-constants-{Guid.NewGuid():N}.env");
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    private static (int ExitCode, string Output) RunValidator(string constantsPath)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(ConstantsProject)!,
        };

        startInfo.ArgumentList.Add("msbuild");
        startInfo.ArgumentList.Add(ConstantsProject);
        startInfo.ArgumentList.Add("-t:ValidateConstantsFile");
        startInfo.ArgumentList.Add("-p:ConstantsFilePath=" + constantsPath);
        startInfo.ArgumentList.Add("-v:m");
        startInfo.ArgumentList.Add("-nologo");

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();

        return (process.ExitCode, output);
    }
}
