/**
 * Маршрут, который Gateway отдаёт из другого сервиса и у которого нет
 * React-страницы: Razor-страница, дашборд или документация.
 */
export interface ExternalRouteConfig {
  path: string;
  name: string;
  /** Полный адрес ссылки. Для путей того же origin совпадает с `path`. */
  href: string;
  type: "external";
}

/**
 * HTML-страницы сервисов, доступные через Gateway, но не через react-router.
 *
 * В `allRoutes` их добавлять нельзя: из этого массива собирается роутер
 * (`Routes.tsx`), и такой путь перехватил бы проксирование Gateway — вместо
 * Razor-страницы браузер получил бы `index.html` клиента. Поэтому страница
 * маршрутов показывает этот список отдельной группой и рендерит ссылки как
 * обычные `<a>`, а не `<Link>`.
 *
 * Пути соответствуют `src/MARS.Gateway/appsettings.json`:
 * - `/storage-ui/index.html` — Razor-страница MediaStorage;
 * - `/egress-proxy/ui` — дашборд mihomo (маршрут `egress-proxy-ui`);
 * - `/tts-player/Player` — Razor-страница TTS-плеера (`/tts-player` +
 *   `Pages/Player.cshtml`, у которого маршрут `/Player`);
 * - `/swagger` — агрегированный Swagger UI самого Gateway.
 */
export const externalRoutes: ExternalRouteConfig[] = [
  {
    path: "/storage-ui/index.html",
    name: "MediaStorage UI",
    href: "/storage-ui/index.html",
    type: "external",
  },
  {
    path: "/egress-proxy/ui",
    name: "Egress Proxy (mihomo)",
    href: "/egress-proxy/ui",
    type: "external",
  },
  {
    path: "/tts-player/Player",
    name: "TTS Player",
    href: "/tts-player/Player",
    type: "external",
  },
  {
    path: "/swagger",
    name: "Swagger UI",
    href: "/swagger",
    type: "external",
  },
];
