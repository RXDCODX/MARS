using System.Text.Json;
using System.Text.RegularExpressions;

namespace MARS.TTS.Tests;

/// <summary>
/// Проверяет, что страница плеера ссылается только на те статические файлы,
/// которые хост реально раздаёт.
/// </summary>
/// <remarks>
/// Статика плеера живёт в RCL и публикуется под
/// <c>/_content/MARS.TTS.Presentation.Player/</c>. Ссылка вида <c>~/lib/...</c>
/// уходит в корень приложения, где файлов нет: в проде такой запрос попадал в
/// catch-all клиента и возвращал <c>index.html</c> с кодом 200. Браузер получал
/// HTML вместо JS, <c>signalR</c> не загружался, и плеер молчал — при этом
/// сервер исправно синтезировал звук и рассылал его в хаб.
/// </remarks>
public class PlayerPageAssetTests
{
    private const string PlayerContentPrefix = "_content/MARS.TTS.Presentation.Player/";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex ScriptSourcePattern = new(
        "<script[^>]*\\ssrc=\"(?<src>[^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeout
    );

    [Fact]
    public void Player_page_scripts_are_served_by_static_web_assets()
    {
        var markup = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Player", "Player.cshtml")
        );

        var sources = ScriptSourcePattern
            .Matches(markup)
            .Select(match => match.Groups["src"].Value)
            .ToArray();

        Assert.NotEmpty(sources);

        var routes = LoadHostAssetRoutes();

        foreach (var source in sources)
        {
            var path = ResolveAppPath(source).TrimStart('/');

            Assert.StartsWith(PlayerContentPrefix, path, StringComparison.Ordinal);
            Assert.True(
                routes.Contains(path),
                $"Страница плеера ссылается на '{source}', а хост не раздаёт '{path}'. "
                    + "Браузер получит 404 или HTML catch-all и не загрузит скрипт."
            );
        }
    }

    /// <summary>
    /// Без PathBase <c>~/</c> разворачивается в корень приложения.
    /// </summary>
    private static string ResolveAppPath(string source) =>
        source.StartsWith("~/", StringComparison.Ordinal) ? source[1..] : source;

    private static HashSet<string> LoadHostAssetRoutes()
    {
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "MARS.TTS.Host.staticwebassets.endpoints.json"
        );

        Assert.True(File.Exists(path), $"Не найден манифест статики: {path}");

        using var manifest = JsonDocument.Parse(File.ReadAllText(path));

        return manifest
            .RootElement.GetProperty("Endpoints")
            .EnumerateArray()
            .Select(endpoint => endpoint.GetProperty("Route").GetString())
            .Where(route => route is not null)
            .ToHashSet(StringComparer.Ordinal)!;
    }
}
