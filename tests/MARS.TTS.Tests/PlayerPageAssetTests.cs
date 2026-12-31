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

    /// <summary>
    /// Ссылки на внешние ресурсы из тегов, которые браузер загружает сам.
    /// </summary>
    private static readonly Regex AssetReferencePattern = new(
        "<(?:script|link|img|source)\\b[^>]*\\b(?:src|href)=\"(?<reference>[^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeout
    );

    /// <summary>
    /// Любая локальная ссылка страницы обязана вести в статику RCL.
    /// </summary>
    /// <remarks>
    /// Проверка не привязана к тегу <c>script</c>: та же ошибка в <c>link</c>,
    /// <c>img</c> или <c>source</c> с <c>~/</c> или корневым путём вернула бы
    /// HTML клиента с кодом 200 вместо файла. Внешние URL и data-URI не
    /// относятся к раздаче RCL и пропускаются.
    /// </remarks>
    [Fact]
    public void Player_page_asset_references_stay_under_the_rcl_content_prefix()
    {
        var markup = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Player", "Player.cshtml")
        );

        var references = AssetReferencePattern
            .Matches(markup)
            .Select(match => match.Groups["reference"].Value)
            .Where(reference => !IsExternalReference(reference))
            .ToArray();

        Assert.NotEmpty(references);

        foreach (var reference in references)
        {
            var path = ResolveAppPath(reference).TrimStart('/');

            Assert.StartsWith(PlayerContentPrefix, path, StringComparison.Ordinal);
        }
    }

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

    [Fact]
    public void Player_page_brand_icons_are_served_by_static_web_assets()
    {
        var markup = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Player", "Player.cshtml")
        );
        var routes = LoadHostAssetRoutes();

        foreach (var icon in new[] { "favicon.svg", "favicon-32.png" })
        {
            var path = PlayerContentPrefix + icon;

            Assert.Contains($"~/{path}", markup, StringComparison.Ordinal);
            Assert.Contains(path, routes);
        }
    }

    /// <summary>
    /// Без PathBase <c>~/</c> разворачивается в корень приложения.
    /// </summary>
    private static string ResolveAppPath(string source) =>
        source.StartsWith("~/", StringComparison.Ordinal) ? source[1..] : source;

    /// <summary>
    /// Внешние адреса и встроенные данные браузер не запрашивает у хоста.
    /// </summary>
    private static bool IsExternalReference(string reference) =>
        reference.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || reference.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || reference.StartsWith("//", StringComparison.Ordinal)
        || reference.StartsWith("data:", StringComparison.OrdinalIgnoreCase);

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
