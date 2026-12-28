import { lazy, Suspense } from "react";

import { PageLoader } from "@/components/LazyLoader";
import Layout from "@/pages/Layout/Layout";

import { registerPrefetchComponents } from "../utils/prefetchRoutes";
import { RouteConfig } from "./RouteConfig";

// Тяжелые админ страницы - lazy loading
const twitchRewardsPageLoader = () => import("@/pages/TwitchRewardsPage");
const TwitchRewardsPage = lazy(twitchRewardsPageLoader);

const autoMessagesPageLoader = () => import("@/pages/AutoMessagesPage");
const AutoMessagesPage = lazy(autoMessagesPageLoader);

const linkRulesPageLoader = () => import("@/pages/LinkRulesPage");
const LinkRulesPage = lazy(linkRulesPageLoader);

const discordPageLoader = () => import("@/pages/DiscordPage");
const DiscordPage = lazy(discordPageLoader);

const mediaCookiesPageLoader = () => import("@/pages/MediaCookiesPage");
const MediaCookiesPage = lazy(mediaCookiesPageLoader);

const voiceClipsPageLoader = () => import("@/pages/VoiceClipsPage");
const VoiceClipsPage = lazy(voiceClipsPageLoader);

const steamPageLoader = () => import("@/pages/SteamPage");
const SteamPage = lazy(steamPageLoader);

const tekkenPageLoader = () => import("@/pages/TekkenPage");
const TekkenPage = lazy(tekkenPageLoader);

const rootStatePageLoader = () =>
  import("@/pages").then(m => ({
    default: m.RootStatePage,
  }));
const RootStatePage = lazy(rootStatePageLoader);

// Загрузчики ниже остались в registerPrefetchComponents: страница нужна не
// только как маршрут, но и для фоновой подгрузки. После удаления дублей
// маршрутов осиротели лишь обёртки lazy() — сам загрузчик нужен.
const environmentVariablesPageLoader = () =>
  import("@/pages").then(m => ({
    default: m.EnvironmentVariablesPage,
  }));

const commandsPageLoader = () =>
  import("@/pages").then(m => ({
    default: m.CommandsPage,
  }));

const twitchUsersPageLoader = () =>
  import("@/pages").then(m => ({
    default: m.TwitchUsersPage,
  }));
const TwitchUsersPage = lazy(twitchUsersPageLoader);

const twitchUserCreatePageLoader = () =>
  import("@/pages").then(m => ({
    default: m.TwitchUserCreatePage,
  }));
const TwitchUserCreatePage = lazy(twitchUserCreatePageLoader);

const twitchUserEditPageLoader = () =>
  import("@/pages").then(m => ({
    default: m.TwitchUserEditPage,
  }));
const TwitchUserEditPage = lazy(twitchUserEditPageLoader);

const wTelegramPageLoader = () =>
  import("@/pages").then(m => ({
    default: m.WTelegramPage,
  }));
const WTelegramPage = lazy(wTelegramPageLoader);

const twitchAuthPageLoader = () =>
  import("@/pages").then(m => ({
    default: m.TwitchAuthPage,
  }));
const TwitchAuthPage = lazy(twitchAuthPageLoader);

const twitchAuthCallbackPageLoader = () =>
  import("@/pages").then(m => ({
    default: m.TwitchAuthCallbackPage,
  }));
const TwitchAuthCallbackPage = lazy(twitchAuthCallbackPageLoader);

const overlayTestPanelLoader = () =>
  import("@/pages").then(m => ({
    default: m.OverlayTestPanel,
  }));
const OverlayTestPanel = lazy(overlayTestPanelLoader);

// Регистрируем админ компоненты для фоновой загрузки
registerPrefetchComponents([
  twitchRewardsPageLoader,
  autoMessagesPageLoader,
  linkRulesPageLoader,
  discordPageLoader,
  mediaCookiesPageLoader,
  voiceClipsPageLoader,
  steamPageLoader,
  tekkenPageLoader,
  environmentVariablesPageLoader,
  rootStatePageLoader,
  commandsPageLoader,
  twitchUsersPageLoader,
  twitchUserCreatePageLoader,
  twitchUserEditPageLoader,
  wTelegramPageLoader,
  twitchAuthPageLoader,
  twitchAuthCallbackPageLoader,
  overlayTestPanelLoader,
]);

// Массив панелей управления (с Layout)
export const adminRoutes: RouteConfig[] = [
  {
    path: "/root-state",
    name: "RootState",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <RootStatePage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/twitch-rewards",
    name: "Twitch награды",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <TwitchRewardsPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/auto-messages",
    name: "Автосообщения",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <AutoMessagesPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/link-rules",
    name: "Правила ссылок",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <LinkRulesPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/discord",
    name: "Discord",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <DiscordPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/media-cookies",
    name: "Cookies медиа",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <MediaCookiesPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/voice-clips",
    name: "Голосовые клипы",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <VoiceClipsPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/steam",
    name: "Steam",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <SteamPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/tekken",
    name: "Tekken",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <TekkenPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/twitch-users",
    name: "Пользователи Twitch",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <TwitchUsersPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/twitch-users/create",
    name: "Создание пользователя Twitch",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <TwitchUserCreatePage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/twitch-users/:id/edit",
    name: "Редактирование пользователя Twitch",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <TwitchUserEditPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/wtelegram",
    name: "WTelegram",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <WTelegramPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/twitch-auth",
    name: "Twitch Auth",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <TwitchAuthPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/twitch-auth/callback",
    name: "Twitch Auth Callback",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <TwitchAuthCallbackPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/overlay-test",
    name: "Тест оверлеев",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <OverlayTestPanel />
        </Suspense>
      </Layout>
    ),
  },
];
