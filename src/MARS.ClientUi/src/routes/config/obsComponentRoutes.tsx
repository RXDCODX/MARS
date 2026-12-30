import { lazy, Suspense } from "react";

import { OBSLazyLoader } from "@/components/LazyLoader";
import {
  OBSComponentWrapper,
  OBSComponentWrapperNoHub,
} from "@/overlays/wrapper";

import { registerPrefetchComponents } from "../utils/prefetchRoutes";
import { RouteConfig } from "./RouteConfig";

// Все OBS компоненты - lazy loading для оптимизации производительности
const afkScreenLoader = () => import("@/overlays/AFKScreen/AFKScreen");
const AFKScreen = lazy(afkScreenLoader);

const tekkenOverlayLoader = () => import("@/overlays/Tekken");
const TekkenOverlay = lazy(tekkenOverlayLoader);

const vipAlertLoader = () => import("@/overlays/VipAlert/VipAlert");
const VipAlert = lazy(vipAlertLoader);

const chatHorizontalLoader = () =>
  import("@/overlays/ChatHorizontal/ChatHorizontal");
const ChatHorizontal = lazy(chatHorizontalLoader);

const chatVerticalLoader = () => import("@/overlays/ChatVertical/ChatVertical");
const ChatVertical = lazy(chatVerticalLoader);

const highliteMessageLoader = () =>
  import("@/overlays/HighliteMessage/HighliteMessage");
const HighliteMessage = lazy(highliteMessageLoader);

const launcherLoader = () =>
  import("@/overlays/SoundRequest/Launcher/Launcher").then(m => ({
    default: m.SoundRequestLauncher,
  }));
const SoundRequestLauncher = lazy(launcherLoader);

// Тяжелые компоненты - lazy loading
const creditsLoader = () => import("@/overlays/Credits/Credits");
const Credits = lazy(creditsLoader);

const adhdControllerLoader = () =>
  import("@/overlays/ADHDLayout").then(m => ({
    default: m.ADHDController,
  }));
const ADHDController = lazy(adhdControllerLoader);

const autoMessageBillboardLoader = () =>
  import("@/overlays/AutoMessageBillboard/AutoMessageBillboard");
const AutoMessageBillboard = lazy(autoMessageBillboardLoader);

const fumoFridayLoader = () =>
  import("@/overlays/FumoFriday").then(m => ({
    default: m.FumoFriday,
  }));
const FumoFriday = lazy(fumoFridayLoader);

const gaoAlertControllerLoader = () =>
  import("@/overlays/GaoAlert/GaoAlertController");
const GaoAlertController = lazy(gaoAlertControllerLoader);

const michaelJacksonLoader = () => import("@/overlays/MichaelJackson");
const MichaelJackson = lazy(michaelJacksonLoader);

const mikuMondayLoader = () =>
  import("@/overlays/MikuMonday/MikuMondayController");
const MikuMonday = lazy(mikuMondayLoader);

const mikuMikuBeamLoader = () =>
  import("@/overlays/MikuMikuBeam").then(m => ({
    default: m.MikuMikuBeamComponent,
  }));
const MikuMikuBeam = lazy(mikuMikuBeamLoader);

const pyroAlertsLoader = () => import("@/overlays/PyroAlerts/PyroAlerts");
const PyroAlerts = lazy(pyroAlertsLoader);

const randomMemLoader = () => import("@/overlays/RandomMem/RandomMem");
const RandomMem = lazy(randomMemLoader);

const scoreboardLoader = () => import("@/overlays/Scoreboard");
const Scoreboard = lazy(scoreboardLoader);

const managerLoader = () => import("@/overlays/ScreenParticles/Manager");
const Manager = lazy(managerLoader);

const waifuAlertsLoader = () => import("@/overlays/WaifuAlerts/WaifuAlerts");
const WaifuAlerts = lazy(waifuAlertsLoader);

const fumoAlertsLoader = () => import("@/overlays/FumoAlerts/FumoAlerts");
const FumoAlerts = lazy(fumoAlertsLoader);

const frogAlertsLoader = () => import("@/overlays/FrogAlerts/FrogAlerts");
const FrogAlerts = lazy(frogAlertsLoader);

const mikuAlertsLoader = () => import("@/overlays/MikuAlerts/MikuAlerts");
const MikuAlerts = lazy(mikuAlertsLoader);

const phonkEditLoader = () =>
  import("@/overlays/PhonkLayout/PhonkLayoutManager");
const PhonkLayoutManager = lazy(phonkEditLoader);

const tikTokEditLoader = () =>
  import("@/overlays/TikTokBigEdit/TikTokLayoutManager");
const TikTokLayoutManager = lazy(tikTokEditLoader);

const predictionsLoader = () => import("@/overlays/Predictions");
const Predictions = lazy(predictionsLoader);

const voiceClipsOverlayLoader = () =>
  import("@/overlays/VoiceClips/VoiceClipsOverlay");
const VoiceClipsOverlay = lazy(voiceClipsOverlayLoader);

import { AllRefundManager } from "./AllRefundLoader";
import { EmojiRouletteManager } from "./EmojiRouletteLoader";

// Регистрируем OBS компоненты для фоновой загрузки
// Эти компоненты загружаются редко, поэтому у них низкий приоритет
registerPrefetchComponents([
  // Легкие компоненты
  afkScreenLoader,
  chatHorizontalLoader,
  chatVerticalLoader,
  highliteMessageLoader,
  // Тяжелые компоненты
  // launcherLoader, - убрано из предзагрузки, чтобы CSS загружался только при рендере компонента
  creditsLoader,
  adhdControllerLoader,
  autoMessageBillboardLoader,
  fumoFridayLoader,
  gaoAlertControllerLoader,
  michaelJacksonLoader,
  mikuMondayLoader,
  mikuMikuBeamLoader,
  pyroAlertsLoader,
  randomMemLoader,
  scoreboardLoader,
  managerLoader,
  waifuAlertsLoader,
  fumoAlertsLoader,
  frogAlertsLoader,
  mikuAlertsLoader,
  tekkenOverlayLoader,
  vipAlertLoader,
  predictionsLoader,
]);

// Массив OBS компонентов (без Layout для интеграции в OBS)
export const obsComponentRoutes: RouteConfig[] = [
  {
    path: "/emoji-roulette",
    name: "Эмодзи-рулетка",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <EmojiRouletteManager />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/all-refund",
    name: "All Refund",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <AllRefundManager />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/tik-tok-manager",
    name: "TikTok Manager",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <TikTokLayoutManager />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/phonk-manager",
    name: "Phonk Manager",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <PhonkLayoutManager />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },

  {
    path: "/MikuMonday",
    name: "Miku Monday",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <MikuMonday />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/mikumikubeam",
    name: "Miku Miku Beam",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <MikuMikuBeam />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/sr/*",
    name: "SR: SoundRequest",
    type: "obs",
    element: (
      <Suspense fallback={<OBSLazyLoader />}>
        <SoundRequestLauncher />
      </Suspense>
    ),
  },
  {
    path: "/MichaelJackson",
    name: "Michael Jackson",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <MichaelJackson />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/credits",
    name: "Титры (RXDCODX)",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <Credits />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/gaoalert",
    name: "Гао алертс",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <GaoAlertController />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/vip-alert",
    name: "VIP Алерт",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <VipAlert />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/adhd",
    name: "ADHD Layout",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <ADHDController />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/automessage",
    name: "Автосообщения (OBS)",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <AutoMessageBillboard />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/pyroalerts",
    name: "Pyro Алерты",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <PyroAlerts />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/randommem",
    name: "Случайные мемы",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <RandomMem />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/waifu",
    name: "Waifu Алерты",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <WaifuAlerts />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/fumo",
    name: "Fumo Алерты",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <FumoAlerts />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/frogs",
    name: "Frog Алерты",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <FrogAlerts />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/miku-roll",
    name: "Miku Алерты",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <MikuAlerts />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/fumofriday",
    name: "Fumo Friday",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <FumoFriday />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/confetti",
    name: "Конфетти",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <Manager />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/scoreboard",
    name: "Скорборд",
    type: "obs",
    element: (
      <OBSComponentWrapperNoHub>
        <Suspense fallback={<OBSLazyLoader />}>
          <Scoreboard />
        </Suspense>
      </OBSComponentWrapperNoHub>
    ),
  },
  {
    path: "/chath",
    name: "Чат горизонтальный",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <ChatHorizontal />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/chatv",
    name: "Чат вертикальный",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <ChatVertical />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/highlite",
    name: "Подсветка сообщений",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <HighliteMessage />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/afkscreen",
    name: "AFK экран",
    type: "obs",
    element: (
      <OBSComponentWrapperNoHub>
        <Suspense fallback={<OBSLazyLoader />}>
          <AFKScreen />
        </Suspense>
      </OBSComponentWrapperNoHub>
    ),
  },
  {
    path: "/tekken-overlay",
    name: "Tekken оверлей",
    type: "obs",
    element: (
      <OBSComponentWrapperNoHub>
        <Suspense fallback={<OBSLazyLoader />}>
          <TekkenOverlay />
        </Suspense>
      </OBSComponentWrapperNoHub>
    ),
  },
  {
    path: "/predictions",
    name: "Предсказания",
    type: "obs",
    element: (
      <OBSComponentWrapper>
        <Suspense fallback={<OBSLazyLoader />}>
          <Predictions />
        </Suspense>
      </OBSComponentWrapper>
    ),
  },
  {
    path: "/speech-recognition",
    name: "Распознавание речи (OBS)",
    type: "obs",
    element: (
      <OBSComponentWrapperNoHub>
        <Suspense fallback={<OBSLazyLoader />}>
          <VoiceClipsOverlay />
        </Suspense>
      </OBSComponentWrapperNoHub>
    ),
  },
];
