export interface NavigationItem {
  label: string;
  path: string;
  icon?: string;
}

export interface NavigationGroup {
  label: string;
  icon?: string;
  children: NavigationItem[];
}

export interface SwaggerEntry {
  key: string;
  label: string;
  /** Имя документа в агрегаторе Gateway: `MARS.<PropertyName из ServiceEndpoints>`. */
  docName?: string;
  href: string;
  testId: string;
  dividerBefore?: boolean;
}

/** Страницы сайта: публичная часть и панель управления. */
export const SITE_PAGES: readonly NavigationItem[] = [
  { label: "Главная", path: "/", icon: "🏠" },
  { label: "Команды", path: "/commands", icon: "⌨️" },
  { label: "Управление алертами", path: "/media-info", icon: "🔔" },
  { label: "Все маршруты", path: "/routes", icon: "🗺️" },
];

/** OBS-компоненты, сгруппированные по назначению. */
export const OBS_COMPONENTS: readonly NavigationGroup[] = [
  {
    label: "Чат",
    icon: "💬",
    children: [
      { label: "Горизонтальный чат", path: "/chath" },
      { label: "Вертикальный чат", path: "/chatv" },
    ],
  },
  {
    label: "Алерты",
    icon: "🔔",
    children: [
      { label: "Pyro Alerts", path: "/pyroalerts" },
      { label: "Waifu Alerts", path: "/waifu" },
      { label: "Highlight Message", path: "/highlite" },
      { label: "Auto Message Billboard", path: "/automessage" },
    ],
  },
  {
    label: "Развлечения",
    icon: "🎮",
    children: [
      { label: "Fumo Friday", path: "/fumofriday" },
      { label: "Random Mem", path: "/randommem" },
      { label: "Экранные частицы", path: "/confetti" },
      { label: "AFK Screen", path: "/afkscreen" },
      { label: "ADHD Controller", path: "/adhd" },
    ],
  },
];

/** Внутренние страницы панели управления. */
export const CONTROL_ROOM_PAGES: readonly NavigationItem[] = [
  { label: "Бизнес-активности", path: "/activity", icon: "📊" },
  { label: "RootState", path: "/root-state", icon: "💾" },
  { label: "Твич награды", path: "/twitch-rewards", icon: "🎁" },
  { label: "Twitch Auth", path: "/twitch-auth", icon: "🔑" },
  { label: "Пользователи Twitch", path: "/twitch-users", icon: "👤" },
  { label: "Автосообщения", path: "/auto-messages", icon: "📨" },
  { label: "Правила ссылок", path: "/link-rules", icon: "🧩" },
  { label: "Discord", path: "/discord", icon: "🛰️" },
  { label: "Cookies медиа", path: "/media-cookies", icon: "🍪" },
  { label: "Голосовые клипы", path: "/voice-clips", icon: "🎙️" },
  { label: "Steam", path: "/steam", icon: "🎮" },
  { label: "Tekken", path: "/tekken", icon: "🥊" },
];

/** Swagger UI агрегатора Gateway. */
const SWAGGER_UI_PATH = "/swagger";

/**
 * Deep-link Swashbuckle на документ агрегатора. Заголовок документа задан в
 * `SwaggerUiExtensions`: `c.SwaggerEndpoint(..., $"MARS.{serviceName}")`, поэтому
 * параметр `urls.primaryName` — это `MARS.<PropertyName из ServiceEndpoints>`.
 */
const swaggerDocHref = (docName: string): string =>
  `${SWAGGER_UI_PATH}/?urls.primaryName=${encodeURIComponent(docName)}`;

interface SwaggerServiceEntry extends Omit<SwaggerEntry, "href"> {
  docName: string;
}

/** Пункт меню сервиса: `href` всегда собирается из `docName`. */
const serviceEntry = ({
  key,
  label,
  docName,
  testId,
  dividerBefore,
}: SwaggerServiceEntry): SwaggerEntry => ({
  key,
  label,
  docName,
  href: swaggerDocHref(docName),
  testId,
  dividerBefore,
});

/**
 * Ссылки на Swagger UI сервисов.
 *
 * Пути относительные, потому что браузер видит единственный origin — Gateway.
 * Он проксирует client-ui и сам раздаёт Swagger-агрегатор, так что `/swagger`
 * гарантированно попадает в него. Прямые адреса сервисов
 * (`http://localhost:60xx/swagger`) существуют только на локальном стенде и в
 * проде мертвы: наружу опубликован лишь порт Gateway, сервисы не выставлены.
 */
export const SWAGGER_ENTRIES: readonly SwaggerEntry[] = [
  {
    key: "gateway-swagger",
    label: "Gateway (Swagger)",
    href: SWAGGER_UI_PATH,
    testId: "nav-swagger-gateway",
  },
  serviceEntry({
    key: "twitch-core",
    label: "TwitchCore",
    docName: "MARS.TwitchCore",
    testId: "nav-swagger-twitch",
    dividerBefore: true,
  }),
  serviceEntry({
    key: "waifu-gacha",
    label: "WaifuGacha",
    docName: "MARS.WaifuGacha",
    testId: "nav-swagger-waifu",
  }),
  serviceEntry({
    key: "shikimori",
    label: "Shikimori",
    docName: "MARS.Shikimori",
    testId: "nav-swagger-shikimori",
  }),
  serviceEntry({
    key: "telegram",
    label: "Telegram",
    docName: "MARS.Telegram",
    testId: "nav-swagger-telegram",
  }),
  serviceEntry({
    key: "discord",
    label: "Discord",
    docName: "MARS.Discord",
    testId: "nav-swagger-discord",
  }),
  serviceEntry({
    key: "commands",
    label: "Commands",
    docName: "MARS.Commands",
    testId: "nav-swagger-commands",
  }),
  serviceEntry({
    key: "sound-request",
    label: "SoundRequest",
    docName: "MARS.SoundRequest",
    testId: "nav-swagger-sound",
  }),
  serviceEntry({
    key: "tts",
    label: "TTS",
    docName: "MARS.TTS",
    testId: "nav-swagger-tts",
  }),
  serviceEntry({
    key: "obs",
    label: "OBS",
    docName: "MARS.OBS",
    testId: "nav-swagger-obs",
  }),
  serviceEntry({
    key: "alerts",
    label: "Alerts",
    docName: "MARS.Alerts",
    testId: "nav-swagger-alerts",
  }),
  serviceEntry({
    key: "scoreboard",
    label: "Scoreboard",
    docName: "MARS.Scoreboard",
    testId: "nav-swagger-scoreboard",
  }),
  serviceEntry({
    key: "media-storage",
    label: "MediaStorage",
    docName: "MARS.MediaStorage",
    testId: "nav-swagger-mediastorage",
  }),
  serviceEntry({
    key: "admin",
    label: "Admin",
    docName: "MARS.Admin",
    testId: "nav-swagger-admin",
  }),
];

export const isActivePath = (pathname: string, path: string): boolean =>
  pathname === path;
