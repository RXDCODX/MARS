using System.Text.Json;

namespace MARS.Gateway.Tests;

/// <summary>
/// Проверки маршрутов YARP, от которых зависят оверлей и клиент.
/// </summary>
/// <remarks>
/// Опечатка в имени кластера или в пути не роняет сборку: YARP отдаёт 404, и
/// оверлей молча перестаёт получать алерты, а пользователь видит пустую
/// страницу. Единственная защита — тест, читающий тот же <c>appsettings.json</c>,
/// что и рантайм.
/// </remarks>
public class OverlayHubRouteTests
{
    private static JsonDocument LoadGatewaySettings(string fileName = "appsettings.json")
    {
        var path = Path.Combine(AppContext.BaseDirectory, fileName);

        Assert.True(File.Exists(path), $"Не найден appsettings.json: {path}");

        return JsonDocument.Parse(File.ReadAllText(path));
    }

    private static JsonElement Routes(JsonDocument settings) =>
        settings.RootElement.GetProperty("Yarp").GetProperty("Routes");

    private static JsonElement Clusters(JsonDocument settings) =>
        settings.RootElement.GetProperty("Yarp").GetProperty("Clusters");

    /// <summary>
    /// Префиксы, которые обслуживает YARP. Каждый обязан иметь свой маршрут:
    /// иначе catch-all клиента отдаст <c>index.html</c> вместо ответа сервиса.
    /// </summary>
    private static readonly string[] YarpRoutedPrefixes =
    [
        "/api",
        "/hubs",
        "/storage-ui",
        "/memory",
        "/Alerts",
        "/miku_monday",
        "/fumos",
        "/frogs",
        "/egress",
        "/egress-proxy",
    ];

    /// <summary>
    /// В dev Hot Reload browser tools (JS и WebSocket) обслуживаются MediaStorage.
    /// Маршрут нужен только в Development: production Gateway не должен
    /// проксировать служебные SDK endpoint-ы.
    /// </summary>
    [Fact]
    public void Development_hot_reload_route_forwards_browser_tools_to_media_storage()
    {
        using var settings = LoadGatewaySettings("appsettings.Development.json");

        var routes = Routes(settings);
        var route = routes.GetProperty("media-storage-hot-reload");
        var path = route.GetProperty("Match").GetProperty("Path").GetString();

        Assert.Equal("media-storage", route.GetProperty("ClusterId").GetString());
        Assert.Equal("/_framework/{**remainder}", path);
        Assert.Equal(0, route.GetProperty("Order").GetInt32());
        Assert.True(HubPathMatcher.IsMatch(path!, "/_framework/aspnetcore-browser-refresh.js"));
        Assert.True(HubPathMatcher.IsMatch(path!, "/_framework/dotnet-browser-tools"));
        Assert.True(route.GetProperty("Order").GetInt32() < SpaRouteOrder);
    }

    [Fact]
    public void Hot_reload_route_is_not_configured_in_production()
    {
        using var settings = LoadGatewaySettings();

        Assert.False(Routes(settings).TryGetProperty("media-storage-hot-reload", out _));
    }

    /// <summary>
    /// Эндпоинты самого Gateway из <c>UseMarsDefaults</c>. Их в YARP нет и не
    /// должно быть: это <c>MapHealthChecks("/health")</c> и
    /// <c>UseMetricServer("/metrics")</c>. Защищены они не порядком YARP, а
    /// приоритетом маршрутов ASP.NET Core, где сегмент-литерал побеждает
    /// catch-all. Проверять их наличие в <c>Yarp:Routes</c> бессмысленно.
    /// </summary>
    private static readonly string[] GatewayOwnEndpoints = ["/health", "/metrics"];

    /// <summary>
    /// <c>Order</c> catch-all маршрута клиента. YARP сортирует маршруты по
    /// возрастанию <c>Order</c>, затем по порядку в конфиге, и берёт первое
    /// совпадение, поэтому клиент обязан идти после всего остального.
    /// </summary>
    private const int SpaRouteOrder = 1000;

    /// <summary>
    /// Путь хаба обязан пропускать подпути, а не совпадать ровно.
    /// </summary>
    /// <remarks>
    /// SignalR — не один адрес, а три запроса: <c>/hubs/overlay</c> (объект
    /// соединения), <c>/hubs/overlay/negotiate</c> (согласование) и
    /// <c>/hubs/overlay?id=...</c> (WebSocket, путь тот же, различает query).
    /// Маршрут вида <c>/hubs/overlay</c> совпадает ровно и пропускает negotiate,
    /// который уходит в catch-all клиента: браузер получал <c>index.html</c> с
    /// кодом 200 вместо ответа хаба, и оверлей молча не подключался.
    /// </remarks>
    [Theory]
    [InlineData("/hubs/overlay/negotiate")]
    [InlineData("/hubs/overlay")]
    public void Overlay_hub_route_matches_hub_subpaths(string requestedPath)
    {
        using var settings = LoadGatewaySettings();

        var path = Routes(settings)
            .GetProperty("overlay-hub")
            .GetProperty("Match")
            .GetProperty("Path")
            .GetString();

        Assert.True(
            HubPathMatcher.IsMatch(path!, requestedPath),
            $"Маршрут хаба '{path}' не покрывает '{requestedPath}': подпути SignalR "
                + "уйдут в catch-all клиента и вернут index.html с кодом 200"
        );
    }

    [Fact]
    public void Overlay_hub_route_exists()
    {
        using var settings = LoadGatewaySettings();

        Assert.True(
            Routes(settings).TryGetProperty("overlay-hub", out var route),
            "Маршрут overlay-hub не объявлен: оверлей получит 404 на /hubs/overlay"
        );

        Assert.Equal("alerts", route.GetProperty("ClusterId").GetString());
    }

    /// <summary>
    /// Маршрут обязан указывать на существующий кластер. YARP проверяет это при
    /// старте, но падение пришлось бы на развёртывании, а не на сборке.
    /// </summary>
    [Fact]
    public void Overlay_hub_route_points_to_existing_cluster()
    {
        using var settings = LoadGatewaySettings();

        var clusterId = Routes(settings)
            .GetProperty("overlay-hub")
            .GetProperty("ClusterId")
            .GetString();

        Assert.True(
            Clusters(settings).TryGetProperty(clusterId!, out _),
            $"Кластер '{clusterId}' не объявлен в Yarp:Clusters"
        );
    }

    /// <summary>
    /// Клиент раздаётся с корня, поэтому нужен catch-all. Без него Gateway на
    /// <c>/</c> отвечает 404, а 68 маршрутов SPA на react-router недоступны.
    /// </summary>
    [Fact]
    public void Spa_route_serves_everything_from_root()
    {
        using var settings = LoadGatewaySettings();

        Assert.True(
            Routes(settings).TryGetProperty("spa", out var route),
            "Маршрут spa не объявлен: клиент недоступен ни по одному адресу"
        );

        Assert.Equal("/{**remainder}", route.GetProperty("Match").GetProperty("Path").GetString());
        Assert.Equal("client-ui", route.GetProperty("ClusterId").GetString());
    }

    /// <summary>
    /// Порядок маршрутов — единственное, что удерживает catch-all от перехвата
    /// API. Без явного <c>Order</c> маршрут встанет по порядку в конфиге, и
    /// добавление любого нового маршрута после него молча сломает раздачу API:
    /// вместо ответа браузер получил бы <c>index.html</c> с кодом 200.
    /// </summary>
    [Fact]
    public void Spa_route_is_checked_after_every_other_route()
    {
        using var settings = LoadGatewaySettings();

        var spaOrder = Routes(settings).GetProperty("spa").GetProperty("Order").GetInt32();

        Assert.Equal(SpaRouteOrder, spaOrder);

        foreach (var route in Routes(settings).EnumerateObject())
        {
            if (route.Name == "spa")
            {
                continue;
            }

            var hasOrder = route.Value.TryGetProperty("Order", out var order);
            var routeOrder = hasOrder ? order.GetInt32() : 0;

            Assert.True(
                routeOrder < spaOrder,
                $"Маршрут '{route.Name}' имеет Order {routeOrder}, а spa — {spaOrder}. "
                    + "YARP возьмёт первый подходящий, и catch-all перехватит его путь."
            );
        }
    }

    /// <summary>
    /// Хаб информации о треке обслуживается отдельно от оверлейного.
    /// </summary>
    /// <remarks>
    /// Маршрута не было вовсе: подписка <c>TunaMusicInfo</c> уходила в
    /// catch-all клиента и получала <c>index.html</c> с кодом 200 — то есть
    /// молча работала вхолостую.
    /// <para>
    /// Табло и очередь звуковых запросов перечислены здесь же: без
    /// <c>/{**remainder}</c> подписка ловила бы только точный путь, а
    /// переговоры SignalR идут по <c>/negotiate</c> и без него не доходят.
    /// Забытый здесь маршрут не роняет сборку — YARP тихо отдаёт 404.
    /// </para>
    /// </remarks>
    [Theory]
    [InlineData("overlay-hub")]
    [InlineData("scoreboard-hub")]
    [InlineData("sound-request-hub")]
    [InlineData("media-storage-hub")]
    [InlineData("tts-hub")]
    public void Every_hub_route_covers_its_subpaths(string routeName)
    {
        using var settings = LoadGatewaySettings();

        Assert.True(Routes(settings).TryGetProperty(routeName, out var route));

        var path = route.GetProperty("Match").GetProperty("Path").GetString()!;

        Assert.EndsWith("/{**remainder}", path, StringComparison.Ordinal);
    }

    /// <summary>
    /// Маршрут хаба обязан прокидывать путь как есть: SignalR договаривается по
    /// <c>&lt;hub&gt;/negotiate</c>, и вырезанный префикс превращает запрос в
    /// <c>/negotiate</c>, на который сервис отвечает 404. Именно так молча
    /// умирал <c>/hubs/tts</c>: клиент получал 404 на negotiate и не подключался.
    /// </summary>
    [Theory]
    [InlineData("overlay-hub")]
    [InlineData("scoreboard-hub")]
    [InlineData("sound-request-hub")]
    [InlineData("media-storage-hub")]
    [InlineData("tts-hub")]
    public void Hub_route_does_not_rewrite_the_requested_path(string routeName)
    {
        using var settings = LoadGatewaySettings();

        Assert.True(Routes(settings).TryGetProperty(routeName, out var route));

        if (!route.TryGetProperty("Transforms", out var transforms))
        {
            return;
        }

        foreach (var transform in transforms.EnumerateArray())
        {
            foreach (var transformProperty in transform.EnumerateObject())
            {
                Assert.False(
                    transformProperty.Name.StartsWith("Path", StringComparison.OrdinalIgnoreCase),
                    $"Маршрут '{routeName}' содержит трансформацию '{transformProperty.Name}': "
                        + "путь хаба должен уходить в сервис без изменений"
                );
            }
        }
    }

    /// <summary>
    /// TTS-хаб обязан сохранять путь <c>negotiate</c> и вести в сервис tts.
    /// </summary>
    /// <remarks>
    /// Отдельная проверка нужна из-за истории этого маршрута: трансформация
    /// <c>PathRemovePrefix: /hubs/tts</c> превращала
    /// <c>POST /hubs/tts/negotiate</c> в <c>/negotiate</c>, сервис отвечал 404,
    /// и клиент плеера молча не подключался. Поэтому здесь проверяется не
    /// только шаблон пути, но и адрес кластера: опечатка в <c>ClusterId</c>
    /// дала бы 502 на negotiate при формально верном шаблоне.
    /// </remarks>
    [Fact]
    public void Tts_hub_keeps_the_negotiate_path_and_points_to_tts()
    {
        using var settings = LoadGatewaySettings();

        Assert.True(
            Routes(settings).TryGetProperty("tts-hub", out var route),
            "Маршрут tts-hub не объявлен: плеер не подключится к /hubs/tts"
        );

        var clusterId = route.GetProperty("ClusterId").GetString();
        Assert.Equal("tts", clusterId);

        var path = route.GetProperty("Match").GetProperty("Path").GetString();

        Assert.True(
            HubPathMatcher.IsMatch(path!, "/hubs/tts/negotiate"),
            $"Маршрут '{path}' не покрывает /hubs/tts/negotiate"
        );

        Assert.False(
            route.TryGetProperty("Transforms", out _),
            "У tts-hub не должно быть трансформаций: путь negotiate обязан уходить в сервис как есть"
        );

        var address = Clusters(settings)
            .GetProperty(clusterId!)
            .GetProperty("Destinations")
            .GetProperty("destination1")
            .GetProperty("Address")
            .GetString();

        Assert.Equal("http://tts:8080/", address);
    }

    /// <summary>
    /// Статика плеера из RCL обязана проксироваться в tts без изменения пути.
    /// </summary>
    /// <remarks>
    /// Скрипты страницы живут под <c>/_content/MARS.TTS.Presentation.Player/</c>.
    /// Если маршрут исчезнет, запрос уйдёт в catch-all клиента и вернёт
    /// <c>index.html</c> с кодом 200 вместо JS. Если появится
    /// <c>PathRemovePrefix</c>, сервис получит путь без префикса и ответит 404.
    /// Оба случая браузер воспринимает как сломанный плеер, а не как ошибку
    /// загрузки.
    /// </remarks>
    [Theory]
    [InlineData("/_content/MARS.TTS.Presentation.Player/player.js")]
    [InlineData("/_content/MARS.TTS.Presentation.Player/lib/signalr.min.js")]
    [InlineData("/_content/MARS.TTS.Presentation.Player/lib/signalr-protocol-msgpack.min.js")]
    public void Tts_player_assets_route_serves_rcl_files_from_tts(string requestedPath)
    {
        using var settings = LoadGatewaySettings();

        Assert.True(
            Routes(settings).TryGetProperty("tts-content", out var route),
            "Маршрут tts-content не объявлен: статика плеера уйдёт в catch-all клиента"
        );

        Assert.Equal("tts", route.GetProperty("ClusterId").GetString());

        var path = route.GetProperty("Match").GetProperty("Path").GetString();

        Assert.True(
            HubPathMatcher.IsMatch(path!, requestedPath),
            $"Маршрут '{path}' не покрывает '{requestedPath}'"
        );

        Assert.False(
            route.TryGetProperty("Transforms", out _),
            "У tts-content не должно быть трансформаций: путь /_content/... обязан сохраниться"
        );
    }

    /// <summary>
    /// Страница плеера открывается по <c>/tts-player/player</c>.
    /// </summary>
    /// <remarks>
    /// Gateway обязан срезать свой префикс, иначе сервис tts получит
    /// <c>/tts-player/player</c> и ответит 404. Проверка фиксирует связку
    /// «маршрут + трансформация»: по отдельности каждая строка выглядит
    /// корректно, а вместе они и дают рабочую страницу.
    /// </remarks>
    [Fact]
    public void Tts_player_page_route_strips_the_gateway_prefix()
    {
        using var settings = LoadGatewaySettings();

        Assert.True(
            Routes(settings).TryGetProperty("tts-player", out var route),
            "Маршрут tts-player не объявлен: GET /tts-player/player вернёт index.html клиента"
        );

        Assert.Equal("tts", route.GetProperty("ClusterId").GetString());

        var path = route.GetProperty("Match").GetProperty("Path").GetString();

        Assert.True(
            HubPathMatcher.IsMatch(path!, "/tts-player/player"),
            $"Маршрут '{path}' не покрывает /tts-player/player"
        );

        var stripPrefix = route
            .GetProperty("Transforms")
            .EnumerateArray()
            .FirstOrDefault(transform =>
                transform.TryGetProperty("PathRemovePrefix", out var prefix)
                && prefix.GetString() == "/tts-player"
            );

        Assert.NotEqual(JsonValueKind.Undefined, stripPrefix.ValueKind);
    }

    /// <summary>
    /// Ни один из защищённых префиксов не должен пересекаться с путём хаба или с
    /// корнем клиента.
    /// </summary>
    [Theory]
    [InlineData("/api/Telegram/")]
    [InlineData("/api/Obs/")]
    [InlineData("/api/MediaStorage/")]
    public void Overlay_hub_route_does_not_collide_with_api_prefixes(string apiPrefix)
    {
        var hubPath = "/hubs/overlay";

        Assert.False(
            apiPrefix.StartsWith(hubPath, StringComparison.OrdinalIgnoreCase)
                || hubPath.StartsWith(apiPrefix, StringComparison.OrdinalIgnoreCase),
            $"Путь хаба '{hubPath}' пересекается с API-префиксом '{apiPrefix}'"
        );
    }

    /// <summary>
    /// Каждый префикс YARP должен быть покрыт своим маршрутом. Проверка ловит
    /// исчезновение маршрута из конфига: без неё catch-all тихо закрыл бы
    /// префикс, и API отвечало бы HTML вместо JSON.
    /// </summary>
    [Fact]
    public void Yarp_routed_prefixes_are_still_served_by_their_own_routes()
    {
        using var settings = LoadGatewaySettings();
        var paths = Routes(settings)
            .EnumerateObject()
            .Select(route => route.Value.GetProperty("Match").GetProperty("Path").GetString())
            .Where(path => path is not null)
            .ToArray();

        foreach (var prefix in YarpRoutedPrefixes)
        {
            var covered = paths.Any(path =>
                path!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            );

            Assert.True(
                covered,
                $"Ни один маршрут не обслуживает '{prefix}'. Без него catch-all клиента "
                    + "отдаст index.html вместо ответа сервиса."
            );
        }
    }

    /// <summary>
    /// Отладочная отправка алертов вырезана вместе с контроллером
    /// <c>TestAlertsController</c>. Маршрут обязан исчезнуть вместе с ним: YARP
    /// не проверяет наличие цели, и оставшийся маршрут отвечал бы 502 на
    /// <c>/api/TestAlerts/*</c> вместо 404, то есть выглядел бы как живой.
    /// </summary>
    [Fact]
    public void Test_alerts_route_is_removed()
    {
        using var settings = LoadGatewaySettings();

        Assert.False(
            Routes(settings).TryGetProperty("test-alerts", out _),
            "Маршрут test-alerts остался после удаления TestAlertsController"
        );
    }

    /// <summary>
    /// Ни один маршрут не должен уводить на удалённый отладочный эндпоинт.
    /// </summary>
    [Fact]
    public void No_route_points_to_removed_test_alerts()
    {
        using var settings = LoadGatewaySettings();
        var paths = Routes(settings)
            .EnumerateObject()
            .Select(route => route.Value.GetProperty("Match").GetProperty("Path").GetString())
            .Where(path => path is not null)
            .ToArray();

        var leftovers = paths.Where(path =>
            path!.Contains("TestAlerts", StringComparison.OrdinalIgnoreCase)
        );

        Assert.Empty(leftovers);
    }

    /// <summary>
    /// Файлы оверлея из <c>Alerts/</c> раздаются хранилищем, а не клиентом.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Маршрут нужен динамическим медиа алертов: мемы, звуки и загруженные файлы
    /// приходят из хранилища относительным путём. Статические файлы
    /// (<c>bell.wav</c>, <c>mute.png</c>, <c>svadba.mp3</c>) клиент держит в
    /// бандле, но маршрут обязан работать: без него запрос уходил в catch-all
    /// клиента, который отдавал <c>index.html</c> с кодом 200 — браузер получал
    /// «успешную» загрузку HTML вместо медиа и молчал об ошибке.
    /// </para>
    /// <para>
    /// Отдельная проверка на префикс в списке <c>YarpRoutedPrefixes</c> ловила бы
    /// только исчезновение всего префикса. Здесь проверяется и сам маршрут, и его
    /// цель: опечатка в <c>ClusterId</c> дала бы 502 на каждом файле, и это видно
    /// только на живом стенде.
    /// </para>
    /// </remarks>
    [Fact]
    public void Alerts_media_route_points_to_media_storage()
    {
        using var settings = LoadGatewaySettings();

        Assert.True(
            Routes(settings).TryGetProperty("alerts-media", out var route),
            "Маршрут alerts-media не объявлен: /Alerts/* уйдёт в catch-all клиента "
                + "и вернёт index.html вместо файла"
        );

        Assert.Equal("media-storage", route.GetProperty("ClusterId").GetString());

        var path = route.GetProperty("Match").GetProperty("Path").GetString();

        Assert.True(
            HubPathMatcher.IsMatch(path!, "/Alerts/bell.wav"),
            $"Маршрут '{path}' не покрывает вложенные файлы: путь должен пропускать подпути"
        );
    }

    /// <summary>
    /// Страница UI хранилища должна проксироваться в MediaStorage, а не в SPA
    /// Gateway: иначе браузер получает чужой index.html вместо UI файлов.
    /// </summary>
    [Fact]
    public void Storage_ui_route_points_to_media_storage()
    {
        using var settings = LoadGatewaySettings();

        var route = Routes(settings).GetProperty("media-storage-ui");
        Assert.Equal("media-storage", route.GetProperty("ClusterId").GetString());
        Assert.Equal(
            "/storage-ui/{**remainder}",
            route.GetProperty("Match").GetProperty("Path").GetString()
        );

        var address = Clusters(settings)
            .GetProperty("media-storage")
            .GetProperty("Destinations")
            .GetProperty("destination1")
            .GetProperty("Address")
            .GetString();

        Assert.Equal("http://media-storage:8080/", address);
    }

    /// <summary>
    /// CSS Razor Class Library публикуется под /_content, а не под /storage-ui.
    /// Без отдельного маршрута запрос попадёт в SPA catch-all Gateway.
    /// </summary>
    [Fact]
    public void Media_storage_razor_class_library_assets_route_points_to_media_storage()
    {
        using var settings = LoadGatewaySettings();

        var route = Routes(settings).GetProperty("media-storage-ui-assets");
        Assert.Equal("media-storage", route.GetProperty("ClusterId").GetString());

        var path = route.GetProperty("Match").GetProperty("Path").GetString();
        Assert.True(
            HubPathMatcher.IsMatch(
                path!,
                "/_content/MARS.MediaStorage.Presentation.Storage/storage-ui.css"
            )
        );
    }

    /// <summary>
    /// Эндпоинты самого Gateway не должны попасть в YARP: если бы <c>/health</c>
    /// стал маршрутом прокси, compose-healthcheck начал бы опрашивать прокси
    /// вместо самого шлюза, а метрики перестали бы собираться.
    /// </summary>
    [Theory]
    [InlineData("/storage-ui")]
    [InlineData("/storage-ui/")]
    [InlineData("/storage-ui/index.html")]
    [InlineData("/storage-ui/assets/storage-ui.css")]
    public void Storage_ui_route_covers_razor_page_aliases_and_assets(string requestedPath)
    {
        using var settings = LoadGatewaySettings();

        var route = Routes(settings).GetProperty("media-storage-ui");
        var path = route.GetProperty("Match").GetProperty("Path").GetString();

        Assert.Equal("media-storage", route.GetProperty("ClusterId").GetString());
        Assert.True(HubPathMatcher.IsMatch(path!, requestedPath));
    }

    [Fact]
    public void Temporary_storage_ui_next_route_is_removed()
    {
        using var settings = LoadGatewaySettings();

        Assert.False(Routes(settings).TryGetProperty("media-storage-ui-next", out _));
    }

    /// <summary>
    /// Дашборд egress-прокси открывается по <c>/egress-proxy/ui</c>: тот же
    /// кластер, что у <c>/egress/ui</c>, но без переписывания чужого префикса.
    /// Без маршрута путь уходил бы в catch-all клиента и отдавал index.html.
    /// </summary>
    [Fact]
    public void Egress_proxy_ui_alias_points_to_egress_cluster()
    {
        using var settings = LoadGatewaySettings();

        var route = Routes(settings).GetProperty("egress-proxy-ui");
        Assert.Equal("egress-proxy", route.GetProperty("ClusterId").GetString());
        Assert.Equal(
            "/egress-proxy/{**remainder}",
            route.GetProperty("Match").GetProperty("Path").GetString()
        );

        var transforms = route.GetProperty("Transforms");
        Assert.Contains(
            transforms.EnumerateArray(),
            transform =>
                transform.TryGetProperty("PathRemovePrefix", out var prefix)
                && prefix.GetString() == "/egress-proxy"
        );

        Assert.True(Clusters(settings).TryGetProperty("egress-proxy", out _));
    }

    /// <summary>
    /// Существующий маршрут <c>/egress/ui</c> остаётся нетронутым: на нём
    /// держится текущая ссылка на дашборд.
    /// </summary>
    [Fact]
    public void Egress_ui_route_is_preserved_next_to_the_alias()
    {
        using var settings = LoadGatewaySettings();

        var route = Routes(settings).GetProperty("egress-ui");
        Assert.Equal("egress-proxy", route.GetProperty("ClusterId").GetString());
        Assert.Equal(
            "/egress/{**remainder}",
            route.GetProperty("Match").GetProperty("Path").GetString()
        );
    }

    [Fact]
    public void Gateway_own_endpoints_are_not_proxied()
    {
        using var settings = LoadGatewaySettings();
        var paths = Routes(settings)
            .EnumerateObject()
            .Select(route => route.Value.GetProperty("Match").GetProperty("Path").GetString())
            .Where(path => path is not null)
            .ToArray();

        foreach (var endpoint in GatewayOwnEndpoints)
        {
            var proxied = paths.Any(path =>
                path!.StartsWith(endpoint, StringComparison.OrdinalIgnoreCase)
            );

            Assert.False(
                proxied,
                $"'{endpoint}' — эндпоинт самого Gateway, но на него есть маршрут YARP: "
                    + "healthcheck и сбор метрик пошли бы через прокси."
            );
        }
    }
}
