using Microsoft.Playwright;

namespace MARS.ClientUi.Tests;

/// <summary>
/// Рендер каждой страницы клиента без падения.
/// </summary>
/// <remarks>
/// <para>
/// Отдельный набор от <c>ClientRouteTests</c> намеренно, хотя маршруты те же самые.
/// Там проверяется «маршрут открылся»: раздача, наличие содержимого, ошибки в
/// консоли. Здесь — ровно одно: <b>не упал рендер</b>. Это разные вопросы, и
/// раньше ответ на второй был случайным.
/// </para>
/// <para>
/// Признак падения рендера — заглушка <c>ErrorBoundary</c>, а не запись в консоли.
/// Граница смонтирована в <c>main.tsx</c> поверх всего приложения, поэтому любое
/// исключение в рендере подменяет экран её заглушкой. До появления
/// <c>data-testid</c> единственным признаком была строка
/// <c>console.error("Uncaught error:", …)</c> из <c>componentDidCatch</c>: убери её —
/// и весь набор останется зелёным, ничего не проверяя. Проверка на саму заглушку
/// такой зависимости не имеет.
/// </para>
/// <para>
/// Положительная сторона признака закрыта модульным тестом
/// <c>ErrorBoundary.test.tsx</c>: он убеждается, что граница показывает заглушку
/// при броске. Без этого «зелёный» здесь означал бы «детектор не работает».
/// </para>
/// <para>
/// Маршруты поделены на две части для разных шардов, а не на <c>[Theory]</c> по
/// каждому маршруту: страница и контекст создаются один раз на часть вместо
/// шестидесяти четырёх. Навигация полной перезагрузкой (<c>GotoAsync</c>)
/// сбрасывает состояние сторов, поэтому утечка между маршрутами исключена.
/// </para>
/// <para>
/// Границы ожидания: не-оверлейные страницы ждут полторы секунды, оверлейные —
/// три. Этого хватает на исключение при монтировании, в эффектах и на первом
/// приходе данных. Ошибки, завязанные на длинную анимационную шкалу (в
/// <c>/mikumikubeam</c> бегущая строка стартует на девятой секунде), в это окно не
/// попадают — это остаточный пробел, и он назван прямо, а не закрыт утверждением,
/// которое на самом деле ничего не проверяет.
/// </para>
/// </remarks>
[Collection(ClientUiCollection.Name)]
public class ClientRenderTests(ClientUiFixture fixture)
{
    /// <summary>Заглушка границы ошибок: её наличие означает упавший рендер.</summary>
    private const string ErrorBoundarySelector = "[data-testid='error-boundary']";

    private const int SiteSettleMs = 1_500;
    private const int ObsSettleMs = 3_000;

    [Fact]
    [Trait("Shard", "B")]
    public Task Каждая_страница_открывается_без_падения_рендера_часть1() =>
        RenderPagesAsync(index => index % 2 == 0);

    [Fact]
    [Trait("Shard", "C")]
    public Task Каждая_страница_открывается_без_падения_рендера_часть2() =>
        RenderPagesAsync(index => index % 2 != 0);

    private async Task RenderPagesAsync(Func<int, bool> include)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var context = await fixture.NewContextAsync(cancellationToken);
        var page = await context.NewPageAsync();

        // Текст исключения — часть сообщения об отказе. Без него красный прогон
        // отвечает на вопрос «какой маршрут упал», но не на «почему», а причину
        // приходилось восстанавливать по коду компонента.
        var errors = new List<string>();

        void Collect(string text)
        {
            if (text.Length > 0)
            {
                errors.Add(text);
            }
        }

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                Collect(message.Text);
            }
        };
        page.PageError += (_, error) => Collect(error);

        var failures = new List<string>();

        try
        {
            var routes = ClientRoutes.All.Where(route => route.ShouldBeOpened).ToArray();

            for (var index = 0; index < routes.Length; index++)
            {
                if (!include(index))
                {
                    continue;
                }

                var route = routes[index];
                var path = ResolvePath(route.Path);
                var settleMs = route.Type == "obs" ? ObsSettleMs : SiteSettleMs;

                errors.Clear();

                if (await FellThroughBoundaryAsync(page, path, settleMs, cancellationToken))
                {
                    failures.Add(Describe(route.Path, errors));
                }
            }
        }
        finally
        {
            await context.CloseAsync();
        }

        Assert.True(
            failures.Count == 0,
            "Рендер упал на маршрутах: "
                + string.Join("; ", failures)
                + ". На экране показана заглушка ErrorBoundary — приложение поймало"
                + " исключение при рендере и заменило экран заглушкой."
        );
    }

    /// <summary>
    /// Собирает отчёт по одному упавшему маршруту: путь и текст исключения.
    /// </summary>
    /// <remarks>
    /// Ошибок на маршруте бывает много — 401, 404, шейдеры, — поэтому берутся
    /// только те, что выглядят исключением React, и только первые три: полный
    /// список уводил бы в сторону от причины, а не добавлял её.
    /// </remarks>
    private static string Describe(string path, IReadOnlyList<string> errors)
    {
        var notable = errors.Where(LooksLikeThrownException).Take(3).ToArray();

        return notable.Length == 0
            ? $"{path} (текст исключения браузер не отдал)"
            : $"{path}: {string.Join(" | ", notable)}";
    }

    private static bool LooksLikeThrownException(string text) =>
        text.Contains("Uncaught", StringComparison.Ordinal)
        || text.Contains("is not a constructor", StringComparison.Ordinal)
        || text.Contains("is not a function", StringComparison.Ordinal)
        || text.Contains("Cannot read", StringComparison.Ordinal)
        || text.Contains("Cannot set", StringComparison.Ordinal)
        || text.Contains("TypeError", StringComparison.Ordinal)
        || text.Contains("ReferenceError", StringComparison.Ordinal);

    /// <summary>
    /// Открывает маршрут и сообщает, показалась ли заглушка границы ошибок.
    /// </summary>
    private async Task<bool> FellThroughBoundaryAsync(
        IPage page,
        string path,
        int settleMs,
        CancellationToken cancellationToken
    )
    {
        await page.GotoAsync(
            // Относительный путь, а не склейка с `BaseUrl`: контексту задан
            // `BaseURL`, и первая склейка давала «http://localhost:10155environment-variables».
            path,
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }
        );

        // Ждём, пока клиент смонтируется: до этого в корне ничего нет, и падение
        // рендера ещё просто не могло произойти.
        await page.WaitForFunctionAsync(
            "() => { const root = document.getElementById('root');"
                + " return root !== null && root.children.length > 0; }",
            null,
            new PageWaitForFunctionOptions { Timeout = 30_000 }
        );

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await page.WaitForSelectorAsync(
                ErrorBoundarySelector,
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Attached,
                    Timeout = settleMs,
                }
            );

            return true;
        }
        catch (TimeoutException)
        {
            // Заглушка не появилась за окно ожидания — ровно то, что нужно.
            return false;
        }
    }

    /// <summary>
    /// Подставляет параметры пути настоящими значениями.
    /// </summary>
    /// <remarks>
    /// <c>/media-info/edit/:id</c> — шаблон react-router, а не адрес: буквальное
    /// <c>:id</c> в строке запроса не совпадёт ни с одним маршрутом.
    /// </remarks>
    private static string ResolvePath(string pattern) =>
        string.Join(
            '/',
            pattern
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => segment.StartsWith(':') ? ClientRoute.ParameterValue : segment)
        );

    /// <summary>
    /// Набор рендера обязан обходить все страницы, а не часть.
    /// </summary>
    /// <remarks>
    /// Без этой проверки сужение условия <c>ShouldBeOpened</c> — например возврат
    /// исключения экранов OBS, как было до раунда пятнадцать, — снова тихо сократило
    /// бы набор вдвое, и он остался бы зелёным. Прежняя проверка требовала лишь
    /// «больше двадцати маршрутов», что верно и для двадцати одного.
    /// <para>
    /// Исключён ровно корневой путь: на нём виден сам факт поднятия стенда, и
    /// проверяют его другие тесты.
    /// </para>
    /// </remarks>
    [Fact]
    [Trait("Shard", "A")]
    public void Обходятся_все_маршруты_кроме_корневого()
    {
        var skipped = ClientRoutes.All.Where(route => !route.ShouldBeOpened).ToArray();

        Assert.True(
            skipped.Length == 1 && skipped[0].Path == "/",
            "Набор рендера обходит не все страницы: пропущены "
                + string.Join(", ", skipped.Select(route => route.Path))
                + ". Исключён может быть только корень."
        );
    }
}
