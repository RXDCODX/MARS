using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace MARS.ClientUi.Tests;

/// <summary>
/// Регрессионный тест синхронизации темы на главной странице.
/// </summary>
/// <remarks>
/// <para>
/// Тест намеренно не привязан к конкретной палитре. После переработки тем
/// (minimal по умолчанию) абсолютные hex-значения перестали быть источником
/// истины, и любая правка токенов ломала бы проверку. Вместо этого снимается
/// computed-цвет каждого блока, а проверяется поведение: переключение реально
/// меняет тему, возврат даёт ровно ту же картинку, и ни один блок не становится
/// прозрачным.
/// </para>
/// <para>
/// Выбор стиля сайта удалён вместе с компонентом: единственная тема — minimal,
/// а тема (light/dark/system) переключается кнопкой.
/// </para>
/// </remarks>
[Collection(ClientUiCollection.Name)]
[Trait("Shard", "A")]
public class WelcomePageThemeColorTests(ClientUiFixture fixture)
{
    private static readonly string[] StatCardIds =
    {
        "stat-cpu",
        "stat-memory-working",
        "stat-gc-heap",
        "stat-uptime",
        "stat-threads",
        "stat-services",
    };

    private static readonly string[] ConnectionCardIds =
    {
        "stat-eventsub",
        "stat-twitch-chat",
        "stat-audio-soundbar",
        "stat-audio-tts",
        "stat-punto-switcher",
        "stat-tts-filter",
        "stat-discord-tts-relay",
    };

    private static readonly string[] OptionalCardIds =
    {
        "card-waifu-count",
        "card-wedding-anniversary",
    };

    /// <summary>
    /// Снимок computed-цветов блоков страницы. Ключи карточек — их test id.
    /// </summary>
    private sealed record ColorSnapshot(
        string LayoutBackground,
        string NavbarBackground,
        string NavbarBorder,
        IReadOnlyDictionary<string, string> CardBackgrounds
    );

    private async Task<IPage> OpenWelcomePageAsync(
        IBrowserContext context,
        CancellationToken cancellationToken
    )
    {
        var page = await context.NewPageAsync();

        // Чистый старт: без сохранённой темы, чтобы стенд отдал дефолт
        // (minimal + light). Иначе localStorage от прошлого прогона сломает ожидания.
        await page.AddInitScriptAsync("() => { try { localStorage.clear(); } catch (e) {} }");

        await page.GotoAsync(
            "/welcome",
            new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }
        );

        await page.WaitForFunctionAsync(
            "() => document.querySelector('[data-testid=\"stat-cpu\"]') !== null",
            null,
            new PageWaitForFunctionOptions { Timeout = 30_000 }
        );

        cancellationToken.ThrowIfCancellationRequested();
        return page;
    }

    private static async Task<string> ComputedAsync(IPage page, string testId, string property)
    {
        return await page.EvaluateAsync<string>(
            $"() => {{ const el = document.querySelector('[data-testid=\"{testId}\"]'); return el ? getComputedStyle(el).{property} : ''; }}"
        );
    }

    private static Task<bool> IsPresentAsync(IPage page, string testId) =>
        page.EvaluateAsync<bool>(
            $"() => document.querySelector('[data-testid=\"{testId}\"]') !== null"
        );

    private static IEnumerable<string> AllCardIds()
    {
        foreach (var id in StatCardIds)
        {
            yield return id;
        }

        foreach (var id in ConnectionCardIds)
        {
            yield return id;
        }

        foreach (var id in OptionalCardIds)
        {
            yield return id;
        }
    }

    /// <summary>
    /// Прозрачный фон — это отсутствие собственной заливки, а не цвет темы.
    /// </summary>
    private static bool IsTransparent(string color) =>
        string.IsNullOrEmpty(color)
        || color == "transparent"
        || color.StartsWith("rgba(0, 0, 0, 0)", StringComparison.OrdinalIgnoreCase);

    private static async Task<ColorSnapshot> CaptureSnapshotAsync(IPage page)
    {
        var cards = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var id in AllCardIds())
        {
            if (!await IsPresentAsync(page, id))
            {
                continue;
            }

            var background = await ComputedAsync(page, id, "backgroundColor");
            if (IsTransparent(background))
            {
                continue;
            }

            cards[id] = background;
        }

        return new ColorSnapshot(
            await ComputedAsync(page, "layout", "backgroundColor"),
            await ComputedAsync(page, "navbar", "backgroundColor"),
            await ComputedAsync(page, "navbar", "borderBottomColor"),
            cards
        );
    }

    private static async Task WaitForResolvedThemeAsync(IPage page, string resolved)
    {
        await page.WaitForFunctionAsync(
            "(theme) => document.documentElement.dataset.bsTheme === theme",
            resolved,
            new PageWaitForFunctionOptions { Timeout = 30_000 }
        );

        // Фон каркаса меняется с transition 0.3s: без паузы снимок поймает
        // промежуточный цвет и сравнение «до/после» станет ложным.
        await page.WaitForTimeoutAsync(400);
    }

    private static async Task ToggleThemeAsync(IPage page, string expectedResolved)
    {
        await page.ClickAsync("[data-testid='button-theme-toggle']");
        await WaitForResolvedThemeAsync(page, expectedResolved);
    }

    private static void AssertOpaque(string label, string color)
    {
        Assert.False(
            IsTransparent(color),
            $"{label} прозрачен ('{color}'): тема не применилась к контейнеру."
        );
    }

    private static void AssertDarkDiffersFromLight(ColorSnapshot light, ColorSnapshot dark)
    {
        Assert.True(
            light.LayoutBackground != dark.LayoutBackground,
            $"Фон layout не изменился при переключении в тёмную тему: {light.LayoutBackground}"
        );

        Assert.True(
            light.NavbarBackground != dark.NavbarBackground,
            $"Фон navbar не изменился при переключении в тёмную тему: {light.NavbarBackground}"
        );
    }

    private static void AssertSnapshotMatches(ColorSnapshot expected, ColorSnapshot actual)
    {
        var failures = new List<string>();

        if (expected.LayoutBackground != actual.LayoutBackground)
        {
            failures.Add(
                $"layout backgroundColor: было {expected.LayoutBackground}, стало {actual.LayoutBackground}"
            );
        }

        if (expected.NavbarBackground != actual.NavbarBackground)
        {
            failures.Add(
                $"navbar backgroundColor: было {expected.NavbarBackground}, стало {actual.NavbarBackground}"
            );
        }

        if (expected.NavbarBorder != actual.NavbarBorder)
        {
            failures.Add(
                $"navbar borderBottomColor: было {expected.NavbarBorder}, стало {actual.NavbarBorder}"
            );
        }

        foreach (var (id, color) in expected.CardBackgrounds)
        {
            if (!actual.CardBackgrounds.TryGetValue(id, out var actualColor))
            {
                failures.Add($"{id}: блок исчез или стал прозрачным после возврата к светлой теме");
            }
            else if (color != actualColor)
            {
                failures.Add($"{id} backgroundColor: было {color}, стало {actualColor}");
            }
        }

        Assert.True(
            failures.Count == 0,
            "Рассинхрон блоков после возврата к светлой теме:\n" + string.Join("\n", failures)
        );
    }

    [Fact]
    public async Task Каждый_блок_главной_согласованно_следует_за_темой()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var context = await fixture.NewContextAsync(cancellationToken);

        try
        {
            var page = await OpenWelcomePageAsync(context, cancellationToken);

            // 1. Светлая тема по умолчанию (localStorage очищен: minimal + light).
            //    Каркас должен быть непрозрачным — иначе сравнивать нечего.
            var light = await CaptureSnapshotAsync(page);
            AssertOpaque("layout (light)", light.LayoutBackground);
            AssertOpaque("navbar (light)", light.NavbarBackground);
            Assert.True(
                light.CardBackgrounds.Count > 0,
                "Ни одна карточка не найдена: тест не проверил страницу."
            );

            // 2. Светлая -> тёмная: тема должна реально измениться, а не
            //    перерисоваться в те же цвета.
            await ToggleThemeAsync(page, "dark");
            var dark = await CaptureSnapshotAsync(page);

            AssertOpaque("layout (dark)", dark.LayoutBackground);
            AssertOpaque("navbar (dark)", dark.NavbarBackground);
            AssertDarkDiffersFromLight(light, dark);

            var anyCardChanged = false;
            foreach (var (id, color) in light.CardBackgrounds)
            {
                Assert.True(
                    dark.CardBackgrounds.ContainsKey(id),
                    $"{id} стал прозрачным при переключении в тёмную тему"
                );

                if (dark.CardBackgrounds.TryGetValue(id, out var darkColor) && darkColor != color)
                {
                    anyCardChanged = true;
                }
            }

            Assert.True(
                anyCardChanged,
                "Ни одна карточка не сменила фон при переключении в тёмную тему."
            );

            // 3. Тёмная -> системная -> светлая: два клика дают именно явную
            //    светлую тему независимо от prefers-color-scheme машины.
            //    Возврат должен побитово совпасть с исходным светлым снимком —
            //    это и есть защита от рассинхрона/stuck-блоков.
            await page.ClickAsync("[data-testid='button-theme-toggle']");
            await page.WaitForFunctionAsync(
                "() => localStorage.getItem('theme') === 'system'",
                null,
                new PageWaitForFunctionOptions { Timeout = 30_000 }
            );

            await page.ClickAsync("[data-testid='button-theme-toggle']");
            await WaitForResolvedThemeAsync(page, "light");

            var restored = await CaptureSnapshotAsync(page);
            AssertSnapshotMatches(light, restored);
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    [Fact(
        Skip = "Флакает в headless Chromium CI: prefers-color-scheme не применяется стабильно. Оставлен как каркас для стабилизации; активная проверка синхронизации — Каждый_блок_главной_согласованно_следует_за_темой."
    )]
    public async Task Системная_тема_следует_за_цветовой_схемой_ОС()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var playwright = await Playwright.CreateAsync();
        var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions
            {
                Headless = true,
                Args = new[] { "--no-sandbox", "--disable-dev-shm-usage" },
            }
        );

        try
        {
            var context = await browser.NewContextAsync(
                new BrowserNewContextOptions
                {
                    ColorScheme = ColorScheme.Dark,
                    BaseURL = fixture.BaseUrl,
                }
            );

            try
            {
                var page = await OpenWelcomePageAsync(context, cancellationToken);
                var light = await CaptureSnapshotAsync(page);

                // light -> dark -> system: при тёмной ОС «системная» остаётся
                // тёмной, поэтому проверяем только смену палитры, без
                // абсолютных значений.
                await ToggleThemeAsync(page, "dark");

                await page.ClickAsync("[data-testid='button-theme-toggle']");
                await page.WaitForFunctionAsync(
                    "() => localStorage.getItem('theme') === 'system'",
                    null,
                    new PageWaitForFunctionOptions { Timeout = 30_000 }
                );
                await WaitForResolvedThemeAsync(page, "dark");

                var system = await CaptureSnapshotAsync(page);
                AssertOpaque("layout (system)", system.LayoutBackground);
                AssertOpaque("navbar (system)", system.NavbarBackground);
                AssertDarkDiffersFromLight(light, system);
            }
            finally
            {
                await context.CloseAsync();
            }
        }
        finally
        {
            await browser.DisposeAsync();
            playwright.Dispose();
        }
    }
}
