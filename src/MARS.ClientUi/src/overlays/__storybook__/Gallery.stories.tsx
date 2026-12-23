import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";
import { type CSSProperties, type ReactNode, useState } from "react";

import { ADHDController } from "@/overlays/ADHDLayout";
import AllRefund from "@/overlays/AllRefund";
import AutoMessageBillboard from "@/overlays/AutoMessageBillboard";
import ChatHorizontal from "@/overlays/ChatHorizontal/ChatHorizontal";
import ChatVertical from "@/overlays/ChatVertical/ChatVertical";
import Credits from "@/overlays/Credits/Credits";
import EmojiRoulette from "@/overlays/EmojiRoulette";
import FrogAlerts from "@/overlays/FrogAlerts/FrogAlerts";
import FumoAlerts from "@/overlays/FumoAlerts/FumoAlerts";
import { FumoFridayController } from "@/overlays/FumoFriday";
import GaoAlertController from "@/overlays/GaoAlert/GaoAlertController";
import HighliteMessage from "@/overlays/HighliteMessage/HighliteMessage";
import MichaelJackson from "@/overlays/MichaelJackson";
import MikuAlerts from "@/overlays/MikuAlerts/MikuAlerts";
import { MikuMikuBeamComponent } from "@/overlays/MikuMikuBeam";
import MikuMondayController from "@/overlays/MikuMonday";
import useMikuMondayStore from "@/overlays/MikuMonday/store";
import PhonkLayoutManager from "@/overlays/PhonkLayout";
import PyroAlerts from "@/overlays/PyroAlerts/PyroAlerts";
import RandomMem from "@/overlays/RandomMem/RandomMem";
import Manager from "@/overlays/ScreenParticles/Manager";
import TikTokLayoutManager from "@/overlays/TikTokBigEdit";
import WaifuAlerts from "@/overlays/WaifuAlerts/WaifuAlerts";
import { MediaAlertPriority, MediaType } from "@/shared/api";
import { createGalleryChatMessages } from "./fixtures";

import { storyMedia } from "./media";
import { waitFor } from "./waitFor";
import { OverlayStoryStage } from "./OverlayStoryStage";
import {
  alertMedia,
  frog,
  fumo,
  gaoAlert,
  husband,
  mikuModule,
  mikuMonday,
  storyUsers,
  waifu,
} from "./wire";

/**
 * Идентификатор стори по её заголовку — тот же, что строит Storybook.
 */
function storyId(title: string): string {
  return title
    .toLowerCase()
    .replaceAll(/[^a-z0-9]+/g, "-")
    .replaceAll(/^-+|-+$/g, "");
}

const GALLERY_CHAT_MESSAGES = createGalleryChatMessages();

interface GalleryEntry {
  id: string;
  title: string;
  storyTitle: string;
  /** Суффикс истории, если первая называется не `Default`. */
  storySuffix?: string;
  /** Узел, который монтируется поверх галереи при активации. */
  node?: ReactNode;
  /** Почему активация недоступна. */
  note?: string;
}

const startMikuMonday = () => useMikuMondayStore.getState().start();
const stopMikuMonday = () => useMikuMondayStore.getState().reset();

const entries: GalleryEntry[] = [
  {
    id: "adhd",
    title: "ADHD-раскладка",
    storyTitle: "OBS Components/ADHDLayout",
    node: (
      <OverlayStoryStage
        event="Adhd"
        variants={[[{ seconds: 20 }]]}
        label="Adhd"
      >
        <ADHDController />
      </OverlayStoryStage>
    ),
  },
  {
    id: "all-refund",
    title: "Полный возврат",
    storyTitle: "OBS Components/AllRefund",
    node: (
      <OverlayStoryStage
        event="AllRefund"
        variants={[[{ user: storyUsers.normal }]]}
        label="AllRefund"
      >
        <AllRefund />
      </OverlayStoryStage>
    ),
  },
  {
    id: "auto-message",
    title: "Автосообщения",
    storyTitle: "Stream Components/AutoMessageBillboard",
    node: (
      <AutoMessageBillboard
        messages={[
          "Привет всем!",
          "Спасибо за поддержку!",
          "Подпишитесь на канал!",
        ]}
      />
    ),
  },
  {
    id: "credits",
    title: "Титры",
    storyTitle: "OBS Components/Credits",
    node: (
      <OverlayStoryStage event="Credits" variants={[[]]} label="Credits">
        <Credits />
      </OverlayStoryStage>
    ),
  },
  {
    id: "emoji-roulette",
    title: "Эмодзи-рулетка",
    storyTitle: "OBS Components/EmojiRoulette",
    node: (
      <OverlayStoryStage
        event="EmojiRoulette"
        variants={[
          [
            {
              user: storyUsers.normal,
              slots: [
                {
                  provider: "twitch",
                  scope: "global",
                  emoteId: "25",
                  name: "Kappa",
                },
                {
                  provider: "twitch",
                  scope: "global",
                  emoteId: "25",
                  name: "Kappa",
                },
                {
                  provider: "twitch",
                  scope: "global",
                  emoteId: "25",
                  name: "Kappa",
                },
              ],
              outcome: "Jackpot",
              refundedPoints: 320,
              refundedRedemptions: 3,
            },
          ],
        ]}
        label="EmojiRoulette"
      >
        <EmojiRoulette />
      </OverlayStoryStage>
    ),
  },
  {
    id: "frog-alerts",
    title: "Рулетка жаб",
    storyTitle: "OBS Components/FrogAlerts",
    node: (
      <OverlayStoryStage
        event="FrogRoll"
        variants={[[{ frog: frog({ pid: 1 }), user: storyUsers.normal }]]}
        label="FrogRoll"
      >
        <FrogAlerts />
      </OverlayStoryStage>
    ),
  },
  {
    id: "fumo-alerts",
    title: "Рулетка фумо",
    storyTitle: "OBS Components/FumoAlerts",
    node: (
      <OverlayStoryStage
        event="FumoRoll"
        variants={[[{ fumo: fumo(), user: storyUsers.normal }]]}
        label="FumoRoll"
      >
        <FumoAlerts />
      </OverlayStoryStage>
    ),
  },
  {
    id: "fumo-friday",
    title: "Fumo Friday",
    storyTitle: "OBS Components/FumoFriday",
    node: (
      <OverlayStoryStage
        event="FumoFriday"
        variants={[[{ user: storyUsers.normal }]]}
        label="FumoFriday"
      >
        <FumoFridayController />
      </OverlayStoryStage>
    ),
  },
  {
    id: "highlite",
    title: "Подсветка сообщения",
    storyTitle: "OBS Components/HighliteMessage",
    node: (
      <OverlayStoryStage
        event="Highlite"
        variants={[
          [
            {
              id: "gallery-highlite",
              color: "#FF7F50",
              message: {
                id: "gallery-highlite",
                userId: "1001",
                userName: "viewer",
                displayName: "Viewer",
                message: "Подсвеченное сообщение",
                chatColor: "#FF7F50",
                isModerator: false,
                isVip: false,
                isBroadcaster: false,
              },
            },
          ],
        ]}
        label="Highlite"
      >
        <HighliteMessage />
      </OverlayStoryStage>
    ),
  },
  {
    id: "gao-alert",
    title: "Gao-алерт",
    storyTitle: "OBS Components/GaoAlert",
    node: (
      <OverlayStoryStage
        event="GaoAlert"
        variants={[[gaoAlert({ isJustText: true, justText: "ГАО!" })]]}
        label="GaoAlert"
      >
        <GaoAlertController />
      </OverlayStoryStage>
    ),
  },
  {
    id: "michael-jackson",
    title: "Michael Jackson",
    storyTitle: "OBS Components/MichaelJackson",
    node: (
      <OverlayStoryStage
        event="MichaelJackson"
        variants={[[]]}
        label="MichaelJackson"
      >
        <MichaelJackson />
      </OverlayStoryStage>
    ),
  },
  {
    id: "miku-alerts",
    title: "Рулетка Мику",
    storyTitle: "OBS Components/MikuAlerts",
    node: (
      <OverlayStoryStage
        event="MikuRoll"
        variants={[[{ module: mikuModule(), user: storyUsers.normal }]]}
        label="MikuRoll"
      >
        <MikuAlerts />
      </OverlayStoryStage>
    ),
  },
  {
    id: "miku-miku-beam",
    title: "Луч Мику Мику",
    storyTitle: "OBS Components/MikuMikuBeam",
    node: (
      <OverlayStoryStage
        event="MikuMikuBeam"
        variants={[[{ users: [{ twitchId: "1001", chatColor: "#FF7F50" }] }]]}
        label="MikuMikuBeam"
      >
        <MikuMikuBeamComponent />
      </OverlayStoryStage>
    ),
  },
  {
    id: "miku-monday",
    title: "Miku Monday",
    storyTitle: "OBS Components/MikuMonday",
    node: (
      <OverlayStoryStage
        event="MikuMonday"
        variants={[[mikuMonday()]]}
        label="MikuMonday"
        setup={startMikuMonday}
        teardown={stopMikuMonday}
      >
        <MikuMondayController />
      </OverlayStoryStage>
    ),
  },
  {
    id: "phonk",
    title: "Phonk",
    storyTitle: "OBS Components/PhonkLayout",
    node: (
      <OverlayStoryStage event="PhonkEdit" variants={[[]]} label="PhonkEdit">
        <PhonkLayoutManager />
      </OverlayStoryStage>
    ),
  },
  {
    id: "pyro-alerts",
    title: "Pyro Alerts",
    storyTitle: "Stream Components/PyroAlerts",
    node: (
      <OverlayStoryStage
        event="Alert"
        variants={[
          [
            alertMedia({
              type: MediaType.Image,
              filePath: storyMedia.image1,
              text: "Алерт",
            }),
          ],
        ]}
        label="Alert"
      >
        <PyroAlerts />
      </OverlayStoryStage>
    ),
  },
  {
    id: "random-mem",
    title: "Рандомный мем",
    storyTitle: "Stream Components/RandomMem",
    node: (
      <OverlayStoryStage
        event="RandomMem"
        variants={[
          [
            alertMedia({
              type: MediaType.Image,
              filePath: storyMedia.image2,
              priority: MediaAlertPriority.Normal,
            }),
          ],
        ]}
        label="RandomMem"
      >
        <RandomMem />
      </OverlayStoryStage>
    ),
  },
  {
    id: "screen-particles",
    title: "Частицы",
    storyTitle: "Stream Components/ScreenParticles/Manager",
    storySuffix: "confetti",
    node: (
      <OverlayStoryStage
        event="MakeScreenParticles"
        variants={[[{ particles: "Confetty" }]]}
        label="Частицы"
      >
        <Manager />
      </OverlayStoryStage>
    ),
  },
  {
    id: "tiktok",
    title: "TikTok-эдит",
    storyTitle: "OBS Components/TikTokBigEdit",
    node: (
      <OverlayStoryStage
        event="TikTokEdit"
        variants={[[{ guid: "gallery-tiktok", text: "TikTok эдит" }]]}
        label="TikTokEdit"
      >
        <TikTokLayoutManager />
      </OverlayStoryStage>
    ),
  },
  {
    id: "waifu-alerts",
    title: "Вайфу-алерты",
    storyTitle: "Stream Components/WaifuAlerts",
    storySuffix: "roll",
    node: (
      <OverlayStoryStage
        event="WaifuRoll"
        variants={[
          [
            {
              waifu: waifu({ shikiId: "1" }),
              husband: husband(),
              displayName: storyUsers.normal.displayName,
              color: storyUsers.normal.chatColor,
            },
          ],
        ]}
        label="WaifuRoll"
      >
        <WaifuAlerts />
      </OverlayStoryStage>
    ),
  },
  {
    id: "afk",
    title: "AFK-экран",
    storyTitle: "OBS Components/AFKScreen",
    note: "Внешний YouTube",
  },
  {
    id: "scoreboard",
    title: "Табло",
    storyTitle: "Stream Components/Scoreboard",
    note: "Отдельный SignalR-хаб",
  },
  {
    id: "sound-request",
    title: "Sound Request",
    storyTitle: "Stream Components/SoundRequest/Launcher",
    note: "REST + SignalR",
  },
  {
    id: "chat-horizontal",
    title: "Чат горизонтальный",
    storyTitle: "Stream Components/ChatHorizontal",
    node: <ChatHorizontal messages={GALLERY_CHAT_MESSAGES} />,
  },
  {
    id: "chat-vertical",
    title: "Чат вертикальный",
    storyTitle: "Stream Components/ChatVertical",
    node: <ChatVertical messages={GALLERY_CHAT_MESSAGES} />,
  },
];

/**
 * Галерея оверлеев: карточки со ссылкой на стори и полноэкранной активацией.
 *
 * Активация монтирует тот же `OverlayStoryStage`, что и стори, поэтому событие
 * идёт тем же путём «фальшивый хаб → шина → компонент».
 */
function GalleryPage() {
  const [selected, setSelected] = useState<string | null>(null);
  const active = entries.find(entry => entry.id === selected) ?? null;

  return (
    <div
      style={{
        minHeight: "100vh",
        padding: 24,
        background: "#12121a",
        color: "#fff",
        fontFamily: "system-ui, sans-serif",
      }}
    >
      <h1 style={{ marginTop: 0 }}>Галерея оверлеев</h1>
      <p style={{ opacity: 0.7 }}>
        Активация монтирует оверлей поверх галереи; стори открывается по ссылке.
      </p>
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fill, minmax(260px, 1fr))",
          gap: 12,
        }}
      >
        {entries.map(entry => (
          <div
            key={entry.id}
            style={{
              padding: 12,
              borderRadius: 10,
              border: "1px solid rgba(255,255,255,0.16)",
              background: "rgba(255,255,255,0.04)",
              display: "flex",
              flexDirection: "column",
              gap: 8,
            }}
          >
            <strong>{entry.title}</strong>
            {entry.note !== undefined && (
              <span style={{ fontSize: 12, opacity: 0.6 }}>{entry.note}</span>
            )}
            <div style={{ display: "flex", gap: 8, marginTop: "auto" }}>
              <button
                type="button"
                data-testid="gallery-activate"
                data-gallery-id={entry.id}
                aria-label={`Активировать: ${entry.title}`}
                disabled={entry.node === undefined}
                onClick={() => setSelected(entry.id)}
                style={galleryButton(entry.node !== undefined)}
              >
                Активировать
              </button>
              <a
                href={`${import.meta.env.BASE_URL}?path=/story/${storyId(
                  entry.storyTitle
                )}--${entry.storySuffix ?? "default"}`}
                aria-label={`Story: ${entry.title}`}
                target="_top"
                style={{
                  ...galleryButton(true),
                  textDecoration: "none",
                  textAlign: "center",
                }}
              >
                Story
              </a>
            </div>
          </div>
        ))}
      </div>

      {active?.node !== undefined && (
        <div
          style={{
            position: "fixed",
            inset: 0,
            background: "#000",
            zIndex: 1_000_000,
          }}
        >
          {active.node}
          <button
            type="button"
            data-testid="gallery-close"
            aria-label="Закрыть активированный оверлей"
            onClick={() => setSelected(null)}
            style={{
              ...galleryButton(true),
              position: "fixed",
              left: 12,
              top: 12,
              zIndex: 2_147_483_647,
            }}
          >
            Закрыть
          </button>
        </div>
      )}
    </div>
  );
}

function galleryButton(enabled: boolean): CSSProperties {
  return {
    flex: 1,
    padding: "6px 10px",
    borderRadius: 6,
    border: "none",
    background: enabled ? "#2f9e44" : "#343a40",
    color: enabled ? "#fff" : "rgba(255,255,255,0.45)",
    cursor: enabled ? "pointer" : "not-allowed",
    fontSize: 13,
    fontWeight: 600,
  };
}

const meta: Meta = {
  title: "OBS Components/Галерея",
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Каталог всех оверлеев с активацией. Статик-сайт на GitHub Pages собирается из этого Storybook.",
      },
    },
  },
  tags: ["overlay"],
};

export default meta;

export const Gallery: StoryObj = {
  render: () => <GalleryPage />,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const activateButtons = canvasElement.querySelectorAll(
      '[data-testid="gallery-activate"]'
    );

    expect(activateButtons.length).toBeGreaterThan(0);

    // Конкретная карточка, а не «первая включённая»: иначе перестановка
    // entries сломает ожидание ADHD-таймера невнятным таймаутом.
    const adhdCard = canvasElement.querySelector(
      '[data-gallery-id="adhd"]'
    ) as HTMLButtonElement | null;

    expect(adhdCard).not.toBeNull();
    expect(adhdCard!.disabled).toBe(false);

    await userEvent.click(adhdCard!);

    // Сцена появляется сразу, а содержимое — после события истории. Проверяем
    // оба шага: и активацию из галереи, и кнопку внутри сцены.
    await waitFor(() =>
      canvasElement.querySelector('[data-testid="story-controls"]')
    );

    await userEvent.click(canvas.getByTestId("story-activate"));

    await waitFor(() =>
      canvasElement.querySelector('[data-testid="text-adhd-timer-value"]')
    );

    await userEvent.click(canvas.getByTestId("gallery-close"));

    await waitFor(
      () =>
        canvasElement.querySelector('[data-testid="text-adhd-timer-value"]') ===
        null
    );
  },
};
