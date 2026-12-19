import "@testing-library/jest-dom/vitest";

// ReactPlayer тянет youtube-video-element, который в jsdom падает на
// textTracks (как в variants/overlayVariants.test.tsx). Информационный
// слой оверлея тестируется без настоящего плеера.
vi.mock("react-player", () => ({ default: () => null }));

import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const hubMocks = vi.hoisted(() => {
  const fakeAdapter = {
    status: "connected",
    subscribeStatus: vi.fn(() => () => {}),
    connect: vi.fn().mockResolvedValue(undefined),
    send: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
    on: vi.fn(() => () => {}),
    off: vi.fn(),
  };
  const connection = {
    acquire: vi.fn(() => () => {}),
    start: vi.fn().mockResolvedValue(fakeAdapter),
    stop: vi.fn().mockResolvedValue(undefined),
    current: vi.fn(() => fakeAdapter),
  };

  return { fakeAdapter, connection };
});

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: hubMocks.connection,
  scoreboardConnection: hubMocks.connection,
  steamConnection: hubMocks.connection,
}));

import { PlayerStateVideoStateEnum } from "@/shared/api";
import {
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import { StreamOverlay } from "./StreamOverlay";
import { useStreamOverlayStore } from "./store/useStreamOverlayStore";
import { seedOverlayStore } from "./variants/__fixtures__/seedOverlayStore";

let transport: RootStateTransport;

beforeEach(() => {
  transport = installRootStateTransport();
  vi.spyOn(console, "error").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "log").mockImplementation(() => {});
  window.localStorage.clear();
});

afterEach(() => {
  transport.restore();
  window.localStorage.clear();
});

describe("StreamOverlay", () => {
  it("показывает пустое состояние, пока playerState равен null", async () => {
    useStreamOverlayStore.setState({
      playerState: null,
      currentProgressSeconds: 0,
      hasUserInteracted: true,
      isInitialized: true,
      localVolume: 100,
      getCurrentTimeRef: null,
    });

    render(<StreamOverlay />);

    expect(
      await screen.findByTestId("obs-video-screen-empty", undefined, {
        timeout: 5000,
      })
    ).toBeInTheDocument();
  });

  it("пробрасывает isPrimary в контекст главного плеера", async () => {
    seedOverlayStore();

    const { unmount } = render(<StreamOverlay isPrimary={false} />);
    expect(useStreamOverlayStore.getState().isMainPlayerContext).toBe(false);
    unmount();

    seedOverlayStore();
    render(<StreamOverlay isPrimary />);
    expect(useStreamOverlayStore.getState().isMainPlayerContext).toBe(true);
  });

  it("рендерит играющий трек из seeded стора", async () => {
    seedOverlayStore();

    render(<StreamOverlay isPrimary />);

    expect(
      await screen.findByTestId("obs-video-screen", undefined, {
        timeout: 10000,
      })
    ).toBeInTheDocument();
    expect(
      await screen.findByText(/Nightcall/, undefined, { timeout: 10000 })
    ).toBeInTheDocument();
  });

  it("в видео-режиме без трека показывает карусель команд", async () => {
    seedOverlayStore({
      withTrack: false,
      videoState: PlayerStateVideoStateEnum.Video,
    });

    render(<StreamOverlay />);

    expect(
      await screen.findByTestId("obs-video-screen-commands", undefined, {
        timeout: 5000,
      })
    ).toBeInTheDocument();
  });

  it("в аудио-режиме без трека не рисует ничего", async () => {
    seedOverlayStore({
      withTrack: false,
      videoState: PlayerStateVideoStateEnum.AudioOnly,
    });

    const { container } = render(<StreamOverlay />);

    const emptyScreen = await screen.findByTestId(
      "obs-video-screen-empty",
      undefined,
      {
        timeout: 5000,
      }
    );

    expect(emptyScreen).toBeInTheDocument();
    expect(emptyScreen.childElementCount).toBe(0);
    expect(container.textContent?.trim()).toBe("");
  });

  const seedNoInteraction = () => {
    useStreamOverlayStore.setState({
      playerState: null,
      currentProgressSeconds: 0,
      hasUserInteracted: false,
      isInitialized: true,
      localVolume: 100,
      getCurrentTimeRef: null,
    });
  };

  it("клик по документу помечает взаимодействие с пользователем", async () => {
    seedNoInteraction();

    render(<StreamOverlay />);
    await screen.findByTestId("obs-video-screen-empty");

    fireEvent.click(document);

    expect(useStreamOverlayStore.getState().hasUserInteracted).toBe(true);
  });

  it("touchstart по документу помечает взаимодействие с пользователем", async () => {
    seedNoInteraction();

    render(<StreamOverlay />);
    await screen.findByTestId("obs-video-screen-empty");

    fireEvent.touchStart(document);

    expect(useStreamOverlayStore.getState().hasUserInteracted).toBe(true);
  });

  it("после размонтирования слушатели взаимодействия сняты", async () => {
    seedNoInteraction();

    const { unmount } = render(<StreamOverlay />);
    await screen.findByTestId("obs-video-screen-empty");

    unmount();
    fireEvent.click(document);
    fireEvent.touchStart(document);

    expect(useStreamOverlayStore.getState().hasUserInteracted).toBe(false);
  });

  it("в PROD слушатели взаимодействия не ставятся", async () => {
    vi.stubEnv("PROD", true);
    try {
      seedNoInteraction();

      render(<StreamOverlay />);
      await screen.findByTestId("obs-video-screen-empty");
      // init(true) мог выставить флаг — возвращаем false уже после маунта,
      // чтобы клик ниже проверялся именно отсутствием слушателей.
      act(() => {
        useStreamOverlayStore.setState({ hasUserInteracted: false });
      });

      fireEvent.click(document);

      expect(useStreamOverlayStore.getState().hasUserInteracted).toBe(false);
    } finally {
      vi.unstubAllEnvs();
    }
  });
});
