import { lazy, Suspense } from "react";
import { Navigate } from "react-router-dom";

import { PageLoader } from "@/components/LazyLoader";
import Layout from "@/pages/Layout/Layout";

import {
  registerCriticalComponents,
  registerPrefetchComponents,
} from "../utils/prefetchRoutes";
import { RouteConfig } from "./RouteConfig";

// КРИТИЧНЫЙ компонент — главная страница загружается сразу.
const welcomePageLoader = () => import("@/pages/WelcomePage/WelcomePage");
const WelcomePage = lazy(welcomePageLoader);

registerCriticalComponents([welcomePageLoader]);

// Остальные страницы - lazy loading для оптимизации производительности
const activityPageLoader = () => import("@/pages/ActivityPage");
const ActivityPage = lazy(activityPageLoader);

const routesPageLoader = () => import("@/pages/RoutesPage/RoutesPage");
const RoutesPage = lazy(routesPageLoader);

// Тяжелые страницы - lazy loading для оптимизации производительности
const randomMemePageLoader = () =>
  import("@/pages/RandomMemePage/RandomMemePage");
const RandomMemePage = lazy(randomMemePageLoader);

const randomMemeDetailsPageLoader = () =>
  import("@/pages/RandomMemePage/pages").then(m => ({
    default: m.RandomMemeDetailsPage,
  }));
const RandomMemeDetailsPage = lazy(randomMemeDetailsPageLoader);

const randomMemeEditPageLoader = () =>
  import("@/pages/RandomMemePage/pages").then(m => ({
    default: m.RandomMemeEditPage,
  }));
const RandomMemeEditPage = lazy(randomMemeEditPageLoader);

const commandsPageLoader = () => import("@/pages/CommandsPage/CommandsPage");
const CommandsPage = lazy(commandsPageLoader);

const mediaInfoListPageLoader = () =>
  import("@/pages/MediaInfoPage/MediaInfoListPage").then(m => ({
    default: m.MediaInfoListPage,
  }));
const MediaInfoListPage = lazy(mediaInfoListPageLoader);

const mediaInfoCreatePageLoader = () =>
  import("@/pages/MediaInfoPage/MediaInfoCreatePage").then(m => ({
    default: m.MediaInfoCreatePage,
  }));
const MediaInfoCreatePage = lazy(mediaInfoCreatePageLoader);

const mediaInfoEditPageLoader = () =>
  import("@/pages/MediaInfoPage/MediaInfoEditPage").then(m => ({
    default: m.MediaInfoEditPage,
  }));
const MediaInfoEditPage = lazy(mediaInfoEditPageLoader);

const mediaInfoVoicePageLoader = () =>
  import("@/pages/MediaInfoPage/MediaInfoVoicePage").then(m => ({
    default: m.MediaInfoVoicePage,
  }));
const MediaInfoVoicePage = lazy(mediaInfoVoicePageLoader);

const environmentVariablesPageLoader = () =>
  import("@/pages/EnvironmentVariablesPage/EnvironmentVariablesPage").then(
    m => ({ default: m.default })
  );

const EnvironmentVariablesPage = lazy(environmentVariablesPageLoader);

const waifuRollPageLoader = () =>
  import("@/pages/WaifuRollPage/WaifuRollPage").then(m => ({
    default: m.default,
  }));

const WaifuRollPage = lazy(waifuRollPageLoader);

// Регистрируем все некритичные компоненты для фоновой загрузки
registerPrefetchComponents([
  // Часто используемые страницы
  activityPageLoader,
  commandsPageLoader,
  routesPageLoader,
  // Тяжелые страницы
  randomMemePageLoader,
  randomMemeDetailsPageLoader,
  randomMemeEditPageLoader,
  mediaInfoListPageLoader,
  mediaInfoCreatePageLoader,
  mediaInfoEditPageLoader,
  mediaInfoVoicePageLoader,
  environmentVariablesPageLoader,
  waifuRollPageLoader,
]);

// Массив основных страниц сайта с Layout
export const mainSiteRoutes: RouteConfig[] = [
  {
    path: "/environment-variables",
    name: "Переменные окружения",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <EnvironmentVariablesPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/waifu-roll",
    name: "WaifuRoll Manager",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <WaifuRollPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/",
    name: "Главная страница",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <WelcomePage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/welcome",
    name: "Welcome",
    type: "site",
    element: <Navigate to="/" replace />,
  },
  {
    path: "/activity",
    name: "Бизнес-активности",
    type: "control panel",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <ActivityPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/commands",
    name: "Команды",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <CommandsPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/routes",
    name: "Все маршруты",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <RoutesPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/media-info",
    name: "Информация о медиа",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <MediaInfoListPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/media-info/create",
    name: "Создание медиа",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <MediaInfoCreatePage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/media-info/edit/:id",
    name: "Редактирование медиа",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <MediaInfoEditPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/media-info/voice",
    name: "Голосовая активация медиа",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <MediaInfoVoicePage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/random-meme",
    name: "Random Meme Manager",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <RandomMemePage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/random-meme/:id",
    name: "Random Meme Details",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <RandomMemeDetailsPage />
        </Suspense>
      </Layout>
    ),
  },
  {
    path: "/random-meme/edit/:id",
    name: "Edit Random Meme",
    type: "site",
    element: (
      <Layout>
        <Suspense fallback={<PageLoader />}>
          <RandomMemeEditPage />
        </Suspense>
      </Layout>
    ),
  },
];
