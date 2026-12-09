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
  href: string;
  testId: string;
  dividerBefore?: boolean;
}

/** Страницы сайта: публичная часть и панель управления. */
export const SITE_PAGES: readonly NavigationItem[] = [
  { label: "Главная", path: "/", icon: "🏠" },
  { label: "О проекте", path: "/about", icon: "ℹ️" },
  { label: "Документация", path: "/docs", icon: "📖" },
  { label: "Команды", path: "/commands", icon: "⌨️" },
  { label: "Контакты", path: "/contacts", icon: "📧" },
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
  { label: "Панель управления", path: "/admin", icon: "⚙️" },
  { label: "Бизнес-активности", path: "/activity", icon: "📊" },
  { label: "Просмотр серверов", path: "/main", icon: "🖥️" },
  { label: "Сервисы", path: "/services", icon: "🔌" },
  { label: "RootState", path: "/root-state", icon: "💾" },
  { label: "Твич награды", path: "/twitch-rewards", icon: "🎁" },
  { label: "Twitch Auth", path: "/twitch-auth", icon: "🔑" },
  { label: "Пользователи Twitch", path: "/twitch-users", icon: "👤" },
  { label: "Автосообщения", path: "/auto-messages", icon: "📨" },
  {
    label: "Telegram ↔ Discord Bridge",
    path: "/telegram-discord-bridge",
    icon: "🔗",
  },
];

/** Ссылки на Swagger UI сервисов (порты локального стенда). */
export const SWAGGER_ENTRIES: readonly SwaggerEntry[] = [
  {
    key: "gateway-swagger",
    label: "Gateway (Swagger)",
    href: "/swagger",
    testId: "nav-swagger-gateway",
  },
  {
    key: "twitch-core",
    label: "TwitchCore",
    href: "http://localhost:6002/swagger",
    testId: "nav-swagger-twitch",
    dividerBefore: true,
  },
  {
    key: "waifu-gacha",
    label: "WaifuGacha",
    href: "http://localhost:6003/swagger",
    testId: "nav-swagger-waifu",
  },
  {
    key: "shikimori",
    label: "Shikimori",
    href: "http://localhost:6027/swagger",
    testId: "nav-swagger-shikimori",
  },
  {
    key: "telegram",
    label: "Telegram",
    href: "http://localhost:6004/swagger",
    testId: "nav-swagger-telegram",
  },
  {
    key: "discord",
    label: "Discord",
    href: "http://localhost:6005/swagger",
    testId: "nav-swagger-discord",
  },
  {
    key: "commands",
    label: "Commands",
    href: "http://localhost:6006/swagger",
    testId: "nav-swagger-commands",
  },
  {
    key: "sound-request",
    label: "SoundRequest",
    href: "http://localhost:6007/swagger",
    testId: "nav-swagger-sound",
  },
  {
    key: "tts",
    label: "TTS",
    href: "http://localhost:6008/swagger",
    testId: "nav-swagger-tts",
  },
  {
    key: "obs",
    label: "OBS",
    href: "http://localhost:6009/swagger",
    testId: "nav-swagger-obs",
  },
  {
    key: "alerts",
    label: "Alerts",
    href: "http://localhost:6010/swagger",
    testId: "nav-swagger-alerts",
  },
  {
    key: "scoreboard",
    label: "Scoreboard",
    href: "http://localhost:6011/swagger",
    testId: "nav-swagger-scoreboard",
  },
  {
    key: "media-storage",
    label: "MediaStorage",
    href: "http://localhost:6013/swagger",
    testId: "nav-swagger-mediastorage",
  },
  {
    key: "admin",
    label: "Admin",
    href: "http://localhost:6014/swagger",
    testId: "nav-swagger-admin",
  },
];

export const isActivePath = (pathname: string, path: string): boolean =>
  pathname === path;
