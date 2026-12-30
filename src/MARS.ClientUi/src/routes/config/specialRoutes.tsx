import { lazy, Suspense } from "react";

import { OBSLazyLoader } from "@/components/LazyLoader";
import { Spinner } from "@/components/ui";

import { registerPrefetchComponents } from "../utils/prefetchRoutes";
import { LegacyVoiceClipsOverlayRedirect } from "./legacy-voice-clips-overlay-redirect";
import { RouteConfig } from "./RouteConfig";

const telegramClipboardCopyPageLoader = () =>
  import("@/pages/TelegramClipboardCopyPage").then(m => ({
    default: m.default,
  }));
const TelegramClipboardCopyPage = lazy(telegramClipboardCopyPageLoader);

const scoreboardAdminPanelLoader = () =>
  import("@/overlays/Scoreboard/AdminPanel/AdminPanel").then(m => ({
    default: m.default,
  }));
const ScoreboardAdminPanel = lazy(scoreboardAdminPanelLoader);

const adhdAdminPanelLoader = () =>
  import("@/overlays/ADHDLayout").then(m => ({
    default: m.ADHDAdminPanel,
  }));
const ADHDAdminPanel = lazy(adhdAdminPanelLoader);

registerPrefetchComponents([
  telegramClipboardCopyPageLoader,
  scoreboardAdminPanelLoader,
  adhdAdminPanelLoader,
]);

// Массив специальных маршрутов
export const specialRoutes: RouteConfig[] = [
  {
    path: "/telegram-copy",
    name: "Telegram copy",
    type: "special",
    element: (
      <Suspense fallback={<Spinner />}>
        <TelegramClipboardCopyPage />
      </Suspense>
    ),
  },
  {
    path: "/scoreboard-admin",
    name: "Админ панель скорборда",
    type: "special",
    element: (
      <Suspense fallback={<OBSLazyLoader />}>
        <ScoreboardAdminPanel />
      </Suspense>
    ),
  },
  {
    path: "/adhd-admin",
    name: "Админ панель ADHD",
    type: "special",
    element: (
      <Suspense fallback={<OBSLazyLoader />}>
        <ADHDAdminPanel />
      </Suspense>
    ),
  },
  {
    path: "/voice-clips-overlay",
    name: "Голосовые клипы (OBS)",
    type: "special",
    element: <LegacyVoiceClipsOverlayRedirect />,
  },
];
