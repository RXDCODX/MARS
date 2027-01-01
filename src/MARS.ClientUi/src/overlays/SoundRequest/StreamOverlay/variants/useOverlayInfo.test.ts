import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({ detail: vi.fn() }));

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: class {
    twitchUsersDetail = mocks.detail;
  },
}));

import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";

import { clearTwitchUserProfileCache } from "../../Player/hooks/useTwitchUserProfile";
import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import { useOverlayInfo } from "./useOverlayInfo";

/** Ручной rAF: tick выполняется только по явному вызову теста. */
function installManualRaf() {
  let callback: FrameRequestCallback | null = null;
  vi.stubGlobal("requestAnimationFrame", (cb: FrameRequestCallback) => {
    callback = cb;
    return 1;
  });
  vi.stubGlobal("cancelAnimationFrame", vi.fn());
  return {
    runFrame() {
      const cb = callback;
      callback = null;
      cb?.(0);
    },
  };
}

const withTrackState = (duration = "PT3M30S") =>
  ({
    state: PlayerStateStateEnum.Playing,
    videoState: PlayerStateVideoStateEnum.Video,
    currentQueueItem: {
      id: "q1",
      requestedByTwitchId: "viewer-1",
      track: {
        id: "t1",
        trackName: "Song",
        authors: ["A", "B"],
        duration,
        artworkUrl: "https://example.test/cover.jpg",
      },
    },
  }) as never;

describe("useOverlayInfo", () => {
  beforeEach(() => {
    clearTwitchUserProfileCache();
    mocks.detail.mockReset();
    mocks.detail.mockResolvedValue({ data: { success: false } });
    useStreamOverlayStore.setState({
      playerState: withTrackState(),
      currentProgressSeconds: 42,
      getCurrentTimeRef: () => 95.25,
    });
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    clearTwitchUserProfileCache();
    useStreamOverlayStore.setState({
      playerState: null,
      currentProgressSeconds: 0,
      getCurrentTimeRef: null,
    });
  });

  it("тик rAF берёт живое время плеера вместо сохранённого прогресса", () => {
    const { runFrame } = installManualRaf();
    const { result } = renderHook(() => useOverlayInfo());

    expect(result.current.hasTrack).toBe(true);
    expect(result.current.title).toBe("Song");
    expect(result.current.authors).toBe("A, B");
    expect(result.current.requester).toBe("viewer-1");
    expect(result.current.durationSeconds).toBe(210);
    expect(result.current.elapsedSeconds).toBe(42);

    act(() => runFrame());

    expect(result.current.elapsedSeconds).toBeCloseTo(95.25);
    expect(result.current.elapsedLabel).toBe("1:35");
    expect(result.current.progressRatio).toBeCloseTo(95.25 / 210);
    expect(result.current.isVideoMode).toBe(true);
  });

  it("нулевое время живого плеера остаётся нулём, без отката к сохранённому прогрессу", () => {
    const { runFrame } = installManualRaf();
    useStreamOverlayStore.setState({
      getCurrentTimeRef: () => 0,
      currentProgressSeconds: 12,
    });

    const { result } = renderHook(() => useOverlayInfo());
    act(() => runFrame());
    expect(result.current.elapsedSeconds).toBe(0);
  });

  it("без получателя времени тик опирается на стор с ограниченным доверием", () => {
    const { runFrame } = installManualRaf();
    useStreamOverlayStore.setState({
      getCurrentTimeRef: null,
      currentProgressSeconds: 30,
    });

    const { result } = renderHook(() => useOverlayInfo());
    act(() => runFrame());
    expect(result.current.elapsedSeconds).toBeCloseTo(30, 1);
  });

  it("при зависшем плеере без подтверждений прогресс замирает через 0.5 с", () => {
    vi.useFakeTimers();
    try {
      vi.setSystemTime(new Date("2026-01-01T00:00:00.000Z"));
      const { runFrame } = installManualRaf();
      useStreamOverlayStore.setState({
        getCurrentTimeRef: null,
        currentProgressSeconds: 30,
      });

      const { result } = renderHook(() => useOverlayInfo());
      vi.advanceTimersByTime(2000);
      act(() => runFrame());
      expect(result.current.elapsedSeconds).toBeCloseTo(30.5, 2);

      vi.advanceTimersByTime(2000);
      act(() => runFrame());
      expect(result.current.elapsedSeconds).toBeCloseTo(30.5, 2);
    } finally {
      vi.useRealTimers();
    }
  });

  it("без профиля показывает ник заказчика по id", () => {
    const { result } = renderHook(() => useOverlayInfo());
    expect(result.current.requester).toBe("viewer-1");
  });

  it("при пустом displayName берёт ник из Twitch-профиля", async () => {
    mocks.detail.mockResolvedValue({
      data: {
        success: true,
        data: {
          twitchId: "viewer-1",
          userLogin: "rxdcodx",
          displayName: "RXDCODX",
        },
      },
    });

    const { result } = renderHook(() => useOverlayInfo());

    await waitFor(() => expect(result.current.requester).toBe("RXDCODX"));
  });

  it("без трека возвращает заглушки и не запускает тики", () => {
    const raf = vi.fn(() => 1);
    vi.stubGlobal("requestAnimationFrame", raf);
    vi.stubGlobal("cancelAnimationFrame", vi.fn());
    useStreamOverlayStore.setState({
      playerState: null,
      currentProgressSeconds: 0,
      getCurrentTimeRef: null,
    });

    const { result } = renderHook(() => useOverlayInfo());
    expect(result.current.hasTrack).toBe(false);
    expect(result.current.title).toBe("Ничего не играет");
    expect(result.current.requester).toBe("аноним");
    expect(result.current.progressRatio).toBe(0);
    expect(raf).not.toHaveBeenCalled();
  });

  it("при пустом SoundRequest показывает browserTrack с бейджем и прогрессом", () => {
    useStreamOverlayStore.setState({
      playerState: {
        id: "state-browser",
        stateVersion: "v-browser",
        state: PlayerStateStateEnum.Stopped,
        videoState: PlayerStateVideoStateEnum.AudioOnly,
        isMuted: false,
        pausedByMute: false,
        volume: 100,
        seekRevision: 0,
        volumeRevision: 0,
        browserTrack: {
          source: "yandex-music",
          title: "Browser Song",
          artist: "Browser Artist",
          album: "Browser Album",
          artworkUrl: "https://example.test/cover.jpg",
          url: "https://music.yandex.ru/album/1/track/2",
          durationSeconds: 200,
          positionSeconds: 30,
          reportedAtUtc: "2020-01-01T00:00:00.000Z",
        },
      } as never,
      currentProgressSeconds: 0,
      getCurrentTimeRef: null,
    });

    const { result } = renderHook(() => useOverlayInfo());

    expect(result.current.hasTrack).toBe(true);
    expect(result.current.isBrowserTrack).toBe(true);
    expect(result.current.title).toBe("Browser Song");
    expect(result.current.authors).toBe("Browser Artist · Browser Album");
    expect(result.current.album).toBe("Browser Album");
    expect(result.current.requester).toBe("Браузер");
    expect(result.current.artworkUrl).toBe("https://example.test/cover.jpg");
    expect(result.current.durationSeconds).toBe(200);
    expect(result.current.durationLabel).toBe("3:20");
    expect(result.current.elapsedLabel).toBe("3:20");
    expect(result.current.progressRatio).toBe(1);
    expect(result.current.hasDuration).toBe(true);
    expect(result.current.isVideoMode).toBe(false);
    expect(result.current.isAudioOnly).toBe(false);
    expect(result.current.browserTrack?.platformLabel).toBe("Яндекс.Музыка");
  });

  it("для обычного трека без длительности сохраняет прогресс и формат времени", () => {
    useStreamOverlayStore.setState({
      playerState: withTrackState("PT0S"),
    });

    const { result } = renderHook(() => useOverlayInfo());

    expect(result.current.isBrowserTrack).toBe(false);
    expect(result.current.durationSeconds).toBe(0);
    expect(result.current.hasDuration).toBe(true);
    expect(result.current.durationLabel).toBe("0:00");
  });
});
