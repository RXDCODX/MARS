/* eslint-disable unicorn/no-null -- null в моках хаба и стора повторяет их реальные типы */
import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";

import { usePlayerStore } from "../stores/usePlayerStore";
import { useSoundRequestPlayer } from "./useSoundRequestPlayer";

const mocks = vi.hoisted(() => ({
  showToast: vi.fn(),
  send: vi.fn(),
  release: vi.fn(),
  acquire: vi.fn(),
  start: vi.fn(),
  handlers: {
    current: null as Record<string, (payload: never) => void> | null,
  },
  stateList: vi.fn(),
  queueList: vi.fn(),
  historyList: vi.fn(),
}));

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: {
    acquire: mocks.acquire,
    start: mocks.start,
  },
}));

vi.mock("@/shared/utils/ToastModal", () => ({
  useToastModal: () => ({ showToast: mocks.showToast }),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class SoundRequestStub {
    soundRequestStateList = mocks.stateList;
    soundRequestQueueList = mocks.queueList;
    soundRequestHistoryQueueItemsList = mocks.historyList;
  }
  return { ...actual, SoundRequest: SoundRequestStub };
});

const makeTrack = (id: string, trackName = `Track ${id}`) => ({
  id,
  trackName,
  authors: ["Author"],
  duration: "00:03:00",
  url: `https://example.test/${id}`,
  lastTimePlays: "2026-01-01T00:00:00.000Z",
  isDeleted: false,
  createdAt: "2026-01-01T00:00:00.000Z",
  updatedAt: "2026-01-01T00:00:00.000Z",
  title: trackName,
});

const makeQueueItem = (id: string, trackId: string) => ({
  id,
  trackId,
  track: makeTrack(trackId),
  queueOrder: 1,
  requestedByTwitchId: "user-1",
  requestedAt: "2026-01-01T00:00:00.000Z",
});

const makePlayerState = (overrides: Record<string, unknown> = {}) => ({
  id: "state-1",
  stateVersion: "v1",
  state: PlayerStateStateEnum.Paused,
  videoState: PlayerStateVideoStateEnum.Video,
  isMuted: false,
  pausedByMute: false,
  volume: 50,
  volumeRevision: 1,
  currentQueueItem: makeQueueItem("qi-current", "track-current"),
  ...overrides,
});

const ok = (data: unknown) => ({
  data: { success: true, message: "", data },
});

async function flush() {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
  });
}

beforeEach(() => {
  vi.useRealTimers();
  vi.clearAllMocks();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "error").mockImplementation(() => {});

  mocks.handlers.current = null;
  mocks.send.mockResolvedValue(undefined);
  mocks.acquire.mockImplementation(
    (handlers: Record<string, (payload: never) => void>) => {
      mocks.handlers.current = handlers;
      return mocks.release;
    }
  );
  mocks.start.mockResolvedValue({ send: mocks.send });
  mocks.stateList.mockResolvedValue(ok(makePlayerState()));
  mocks.queueList.mockResolvedValue(
    ok([makeQueueItem("qi-2", "track-2"), makeQueueItem("qi-3", "track-3")])
  );
  mocks.historyList.mockResolvedValue(ok([makeQueueItem("qi-h1", "track-h1")]));

  usePlayerStore.setState({
    playerState: null,
    queue: [],
    history: [],
    volume: 0,
    loading: false,
    actions: null,
  });
});

describe("useSoundRequestPlayer", () => {
  it("loads initial state, queue and history and registers actions", async () => {
    const { result, unmount } = renderHook(() => useSoundRequestPlayer());
    await flush();

    await waitFor(() => {
      expect(usePlayerStore.getState().playerState).toBeTruthy();
    });
    expect(usePlayerStore.getState().volume).toBe(50);
    expect(mocks.acquire).toHaveBeenCalledWith(
      expect.objectContaining({
        PlayerStateChange: expect.any(Function),
        QueueChanged: expect.any(Function),
      })
    );
    expect(mocks.start).toHaveBeenCalled();
    expect(result.current.queue).toHaveLength(2);
    expect(result.current.history).toHaveLength(1);
    expect(result.current.displayedVideos.map(v => v.id)).toEqual([
      "track-current",
      "track-2",
      "track-3",
    ]);
    expect(usePlayerStore.getState().actions).toBeTruthy();

    unmount();
    expect(mocks.release).toHaveBeenCalled();
  });

  it("sends play/pause/toggle/stop through FrontStateChange", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );

    await act(async () => {
      await result.current.handlePlay();
    });
    expect(mocks.send).toHaveBeenCalledWith(
      "FrontStateChange",
      expect.objectContaining({ state: PlayerStateStateEnum.Playing })
    );

    await act(async () => {
      await result.current.handlePause();
    });
    expect(mocks.send).toHaveBeenCalledWith(
      "FrontStateChange",
      expect.objectContaining({ state: PlayerStateStateEnum.Paused })
    );

    // Reference state is Paused, so toggle goes to Playing.
    await act(async () => {
      await result.current.handleTogglePlayPause();
    });
    expect(mocks.send).toHaveBeenLastCalledWith(
      "FrontStateChange",
      expect.objectContaining({ state: PlayerStateStateEnum.Playing })
    );

    await act(async () => {
      await result.current.handleStop();
    });
    expect(mocks.send).toHaveBeenLastCalledWith(
      "FrontStateChange",
      expect.objectContaining({ state: PlayerStateStateEnum.Stopped })
    );
    expect(usePlayerStore.getState().loading).toBe(false);
  });

  it("skip/play-next/previous send hub methods and refetch queue+history", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    mocks.queueList.mockClear();
    mocks.historyList.mockClear();

    await act(async () => {
      await result.current.handleSkip();
    });
    expect(mocks.send).toHaveBeenCalledWith("SkipTrack");
    expect(mocks.queueList).toHaveBeenCalled();
    expect(mocks.historyList).toHaveBeenCalledWith({ count: 5 });

    await act(async () => {
      await result.current.handlePlayNext();
    });
    expect(mocks.send).toHaveBeenLastCalledWith("SkipTrack");

    await act(async () => {
      await result.current.handlePlayPrevious();
    });
    expect(mocks.send).toHaveBeenLastCalledWith("PlayPrevious");
  });

  it("volume change coalesces sends and ignores stale hub echoes by revision", async () => {
    let resolveFirst: ((value: unknown) => void) | null = null;
    let resolveSecond: ((value: unknown) => void) | null = null;
    mocks.send.mockImplementation((method: string, value: number) => {
      if (method !== "SetVolume") {
        return Promise.resolve(undefined);
      }
      if (value === 60) {
        return new Promise(resolve => {
          resolveFirst = resolve;
        });
      }
      if (value === 80) {
        return new Promise(resolve => {
          resolveSecond = resolve;
        });
      }
      return Promise.resolve({ volume: value, volumeRevision: 9 });
    });

    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    mocks.send.mockClear();

    act(() => {
      result.current.handleVolumeChange(60);
    });
    expect(usePlayerStore.getState().volume).toBe(60);
    expect(mocks.send).toHaveBeenCalledTimes(1);
    expect(mocks.send).toHaveBeenLastCalledWith("SetVolume", 60);

    act(() => {
      result.current.handleVolumeChange(65);
      result.current.handleVolumeChange(70);
      result.current.handleVolumeChange(80);
    });
    expect(usePlayerStore.getState().volume).toBe(80);
    expect(mocks.send).toHaveBeenCalledTimes(1);

    await act(async () => {
      resolveFirst?.({ volume: 60, volumeRevision: 2 });
      await Promise.resolve();
    });
    await waitFor(() => expect(mocks.send).toHaveBeenCalledTimes(2));
    expect(mocks.send).toHaveBeenLastCalledWith("SetVolume", 80);

    await act(async () => {
      resolveSecond?.({ volume: 80, volumeRevision: 3 });
      await Promise.resolve();
    });

    expect(usePlayerStore.getState().volume).toBe(80);
    expect(mocks.send).toHaveBeenCalledTimes(2);

    // Старый echo с меньшей ревизией не сдвигает ползунок.
    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({ volume: 60, volumeRevision: 2 }) as never
      );
    });
    expect(usePlayerStore.getState().volume).toBe(80);

    // Внешнее изменение с более новой ревизией применяется.
    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({ volume: 33, volumeRevision: 4 }) as never
      );
    });
    expect(usePlayerStore.getState().volume).toBe(33);
  });

  it("mute and video toggles send the next values", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );

    await act(async () => {
      await result.current.handleMute();
    });
    expect(mocks.send).toHaveBeenLastCalledWith(
      "FrontStateChange",
      expect.objectContaining({ isMuted: true })
    );

    await act(async () => {
      await result.current.handleToggleVideoState();
    });
    expect(mocks.send).toHaveBeenLastCalledWith(
      "FrontStateChange",
      expect.objectContaining({
        videoState: PlayerStateVideoStateEnum.NoVideo,
      })
    );

    mocks.send.mockClear();
    await act(async () => {
      // Reference is still Video: setting Video is a no-op.
      await result.current.handleSetVideoState(PlayerStateVideoStateEnum.Video);
    });
    expect(mocks.send).not.toHaveBeenCalled();

    await act(async () => {
      await result.current.handleSetVideoState(
        PlayerStateVideoStateEnum.AudioOnly
      );
    });
    expect(mocks.send).toHaveBeenCalledWith(
      "FrontStateChange",
      expect.objectContaining({
        videoState: PlayerStateVideoStateEnum.AudioOnly,
      })
    );
  });

  it("applies hub PlayerStateChange and QueueChanged payloads", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );

    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({
          volume: 42,
          state: PlayerStateStateEnum.Playing,
          currentQueueItem: makeQueueItem("qi-x", "track-x"),
        }) as never
      );
    });
    expect(usePlayerStore.getState().volume).toBe(42);
    expect(
      usePlayerStore.getState().playerState?.currentQueueItem?.track?.id
    ).toBe("track-x");

    act(() => {
      mocks.handlers.current?.QueueChanged({
        queue: [
          {
            ...makeQueueItem("qi-9", "track-9"),
            track: {
              ...makeTrack("track-9"),
              duration: undefined,
              durationSeconds: 125,
            },
          },
        ],
      } as never);
    });
    expect(usePlayerStore.getState().queue).toHaveLength(1);
    expect(usePlayerStore.getState().queue[0]?.track).toMatchObject({
      id: "track-9",
      duration: "00:02:05",
    });
    expect(result.current.queue).toHaveLength(1);

    // Invalid payload leaves the queue alone.
    act(() => {
      mocks.handlers.current?.QueueChanged(null as never);
    });
    expect(usePlayerStore.getState().queue).toHaveLength(1);
  });

  it("fetchQueue handler reloads the queue into the store", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );

    mocks.queueList.mockResolvedValueOnce(
      ok([makeQueueItem("qi-new", "track-new")])
    );
    await act(async () => {
      await result.current.fetchQueue();
    });
    expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual(["qi-new"]);
  });

  it("shows toast when skip is called without a connection", async () => {
    mocks.start.mockRejectedValue(new Error("no hub"));
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();

    await act(async () => {
      await result.current.handleSkip();
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false })
    );

    await act(async () => {
      await result.current.handlePlayPrevious();
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false })
    );
  });

  it("shows toast when sending FrontStateChange fails", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );

    mocks.send.mockRejectedValueOnce(new Error("send failed"));
    await act(async () => {
      await result.current.handlePlay();
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false })
    );
    expect(usePlayerStore.getState().loading).toBe(false);
  });

  it("логирует ошибку подключения хаба и отпускает владение при размонтировании", async () => {
    mocks.start.mockRejectedValue(new Error("hub down"));
    const { unmount } = renderHook(() => useSoundRequestPlayer());
    await flush();
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("Ошибка подключения к хабу"),
      expect.anything()
    );
    unmount();
    expect(mocks.release).toHaveBeenCalled();
  });

  it("логирует ошибку загрузки очереди при обновлении состояния", async () => {
    mocks.queueList.mockRejectedValue(new Error("queue down"));
    renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await flush();
    expect(console.error).toHaveBeenCalled();
  });

  it("проводит browserTrack через REST-снимок, SignalR и обновления состояния", async () => {
    const browserTrack = {
      source: "yandex-music",
      title: "Browser Song",
      artist: "Browser Artist",
      album: "Browser Album",
      artworkUrl: "https://example.test/art.jpg",
      url: "https://music.yandex.ru/album/1/track/2",
      durationSeconds: 180,
      positionSeconds: 12,
      reportedAtUtc: "2026-01-01T12:00:00.000Z",
    };
    mocks.stateList.mockResolvedValueOnce(
      ok(
        makePlayerState({
          currentQueueItem: undefined,
          currentQueueItemId: undefined,
          state: PlayerStateStateEnum.Stopped,
          browserTrack,
        })
      )
    );

    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState?.browserTrack).toEqual(
        browserTrack
      )
    );

    // Локальное обновление (mute) отправляет состояние с тем же browserTrack.
    await act(async () => {
      await result.current.handleMute();
    });
    expect(mocks.send).toHaveBeenCalledWith(
      "FrontStateChange",
      expect.objectContaining({ browserTrack })
    );

    // SignalR обновляет трек браузера.
    const updatedTrack = { ...browserTrack, title: "Fresh Browser Song" };
    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({
          currentQueueItem: undefined,
          currentQueueItemId: undefined,
          browserTrack: updatedTrack,
        }) as never
      );
    });
    expect(usePlayerStore.getState().playerState?.browserTrack).toEqual(
      updatedTrack
    );

    // SignalR с null очищает трек браузера.
    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({
          currentQueueItem: undefined,
          currentQueueItemId: undefined,
          browserTrack: null,
        }) as never
      );
    });
    expect(usePlayerStore.getState().playerState?.browserTrack).toBeNull();
  });
});
