using System.IO;
using System.Linq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

namespace MARS.Shared.Tests.Configuration.Constants;

/// <summary>
/// Разбор .constants теми же правилами, что и MSBuild-валидатор: файл читается
/// и в рантайме, а испорченная строка не должна уносить остальные значения.
/// </summary>
public class ConstantsFileTests
{
    [Fact]
    public void ParsesValuesInFileOrderAndIgnoresComments()
    {
        var content = ConstantsFile.Parse([
            "# описание",
            "# Где в C#: src/X.cs: X.Y",
            "B_SECOND=2",
            "",
            "# ещё одна",
            "A_FIRST=with=equals",
        ]);

        Assert.Empty(content.Errors);
        Assert.Equal(["B_SECOND", "A_FIRST"], content.Values.Select(pair => pair.Key));
        Assert.Equal("with=equals", content.Values[1].Value);
    }

    [Fact]
    public void RejectsDuplicateKey()
    {
        var content = ConstantsFile.Parse(["A_KEY=1", "A_KEY=2"]);

        var error = Assert.Single(content.Errors);
        Assert.Contains("уже объявлен", error, StringComparison.Ordinal);
        Assert.Single(content.Values);
    }

    [Theory]
    [InlineData("A_KEY=")]
    [InlineData("A_KEY=<value>")]
    [InlineData("A_KEY=TODO")]
    [InlineData("A_KEY=CHANGE_ME")]
    [InlineData("A_KEY=REPLACE_ME")]
    [InlineData("строка без разделителя")]
    public void RejectsInvalidLine(string line)
    {
        var content = ConstantsFile.Parse([line]);

        Assert.Single(content.Errors);
        Assert.Empty(content.Values);
    }

    [Fact]
    public void ReadsFileFromDisk()
    {
        var directory = Directory.CreateTempSubdirectory("mars-constants-file-");

        try
        {
            var path = Path.Combine(directory.FullName, ".constants");
            File.WriteAllLines(path, ["MEDIA_GIT_ENABLED=false"]);

            var content = ConstantsFile.Read(path);

            Assert.Empty(content.Errors);
            Assert.Equal("MEDIA_GIT_ENABLED", Assert.Single(content.Values).Key);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Текст ошибки содержит ключ, но не значение: журнал не должен раскрывать
    /// содержимое константы.
    /// </summary>
    [Fact]
    public void ErrorTextDoesNotContainValue()
    {
        const string Value = "TOP_SECRET_VALUE";
        var content = ConstantsFile.Parse([$"A_KEY={Value}", $"A_KEY={Value}"]);

        var error = Assert.Single(content.Errors);
        Assert.DoesNotContain(Value, error, StringComparison.Ordinal);
    }
}
