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

describe("useSoundRequestPlayer: ветки загрузки состояния", () => {
  it("success=false от stateList логируется и не пишет состояние", async () => {
    mocks.stateList.mockResolvedValue({
      data: { success: false, message: "bad", data: makePlayerState() },
    });
    renderHook(() => useSoundRequestPlayer());
    await flush();
    expect(usePlayerStore.getState().playerState).toBeNull();
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("API вернул success=false"),
      expect.anything()
    );
  });

  it("пустой data при success=true предупреждает и не пишет состояние", async () => {
    mocks.stateList.mockResolvedValue({
      data: { success: true, message: "", data: null },
    });
    renderHook(() => useSoundRequestPlayer());
    await flush();
    expect(usePlayerStore.getState().playerState).toBeNull();
    expect(console.warn).toHaveBeenCalledWith(
      expect.stringContaining("API не вернул данные")
    );
  });

  it("исключение stateList логируется как ошибка загрузки состояния", async () => {
    mocks.stateList.mockRejectedValue(new Error("state down"));
    renderHook(() => useSoundRequestPlayer());
    await flush();
    expect(usePlayerStore.getState().playerState).toBeNull();
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("Ошибка загрузки состояния плеера"),
      expect.anything()
    );
  });
});

describe("useSoundRequestPlayer: fetchQueue/fetchHistory ветки ошибок", () => {
  it("fetchQueue: success=false и исключение логируются, очередь не трогается", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));
    const before = usePlayerStore.getState().queue;

    mocks.queueList.mockResolvedValueOnce({
      data: { success: false, message: "bad", data: [] },
    });
    await act(async () => {
      await result.current.fetchQueue();
    });
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("API очереди вернул success=false"),
      expect.anything()
    );
    expect(usePlayerStore.getState().queue).toBe(before);

    mocks.queueList.mockRejectedValueOnce(new Error("queue down"));
    await act(async () => {
      await result.current.fetchQueue();
    });
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("Ошибка загрузки очереди"),
      expect.anything()
    );
    expect(usePlayerStore.getState().queue).toBe(before);
  });

  it("skip при падающей истории логирует ошибку истории, при падающей очереди — очереди", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));

    mocks.historyList.mockRejectedValueOnce(new Error("history down"));
    await act(async () => {
      await result.current.handleSkip();
    });
    expect(mocks.send).toHaveBeenCalledWith("SkipTrack");
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("Ошибка загрузки истории"),
      expect.anything()
    );

    mocks.queueList.mockRejectedValueOnce(new Error("queue down"));
    await act(async () => {
      await result.current.handleSkip();
    });
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("Ошибка загрузки очереди"),
      expect.anything()
    );
    expect(usePlayerStore.getState().loading).toBe(false);
  });
});

describe("useSoundRequestPlayer: ветки ошибок отправки", () => {
  it("handlePlayPrevious при ошибке send показывает toast и снимает loading", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));

    mocks.send.mockRejectedValueOnce(new Error("send down"));
    await act(async () => {
      await result.current.handlePlayPrevious();
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false })
    );
    expect(usePlayerStore.getState().loading).toBe(false);
  });

  it("handleSkip при ошибке send логирует ошибку и снимает loading", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));

    mocks.send.mockRejectedValueOnce(new Error("send down"));
    await act(async () => {
      await result.current.handleSkip();
    });
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("Ошибка при пропуске трека"),
      expect.anything()
    );
    expect(usePlayerStore.getState().loading).toBe(false);
  });

  it("без подключения FrontStateChange-команды предупреждают и не шлют", async () => {
    mocks.start.mockRejectedValue(new Error("no hub"));
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();

    await act(async () => {
      await result.current.handlePlay();
    });
    await act(async () => {
      await result.current.handlePause();
    });
    await act(async () => {
      await result.current.handleStop();
    });

    expect(mocks.send).not.toHaveBeenCalled();
    expect(console.warn).toHaveBeenCalledWith(
      expect.stringContaining("Нет подключения или состояния")
    );
    expect(usePlayerStore.getState().loading).toBe(false);
  });
});

describe("useSoundRequestPlayer: хаб-события и displayedVideos", () => {
  it("PlayerStateChange с нечисловой громкостью не трогает стор-громкость", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));
    expect(usePlayerStore.getState().volume).toBe(50);

    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({ volume: NaN, volumeRevision: 2 }) as never
      );
    });
    expect(usePlayerStore.getState().playerState?.volume).toBe(50);
    expect(usePlayerStore.getState().volume).toBe(50);

    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({ volume: 42, volumeRevision: 3 }) as never
      );
    });
    expect(usePlayerStore.getState().volume).toBe(42);

    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({ volume: undefined, volumeRevision: 4 }) as never
      );
    });
    expect(usePlayerStore.getState().volume).toBe(42);
  });

  it("частые progress/volume обновления не перезапрашивают очередь и историю", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));
    mocks.queueList.mockClear();
    mocks.historyList.mockClear();

    for (let index = 0; index < 5; index += 1) {
      act(() => {
        mocks.handlers.current?.PlayerStateChange(
          makePlayerState({
            volume: 50 + index,
            volumeRevision: 2 + index,
            currentTrackProgress: `00:00:${10 + index}`,
          }) as never
        );
      });
    }
    await flush();
    expect(mocks.queueList).not.toHaveBeenCalled();
    expect(mocks.historyList).not.toHaveBeenCalled();

    act(() => {
      mocks.handlers.current?.PlayerStateChange(
        makePlayerState({
          currentQueueItemId: "qi-next",
          currentQueueItem: makeQueueItem("qi-next", "track-next"),
          volume: 70,
          volumeRevision: 10,
        }) as never
      );
    });
    await flush();
    await waitFor(() => expect(mocks.queueList).toHaveBeenCalledTimes(1));
    expect(mocks.historyList).toHaveBeenCalledTimes(1);
  });

  it("QueueChanged с массивом payload игнорируется; элемент без трека нормализуется", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));
    const before = usePlayerStore.getState().queue;

    act(() => {
      mocks.handlers.current?.QueueChanged([] as never);
    });
    expect(usePlayerStore.getState().queue).toBe(before);

    act(() => {
      mocks.handlers.current?.QueueChanged({
        queue: [
          { ...makeQueueItem("qi-x", "track-x"), track: null },
          "raw-string-item",
        ],
      } as never);
    });
    const queue = usePlayerStore.getState().queue as unknown[];
    expect(queue).toHaveLength(2);
    expect(queue[0]).toMatchObject({ id: "qi-x", track: null });
    expect(queue[1]).toBe("raw-string-item");
  });

  it("displayedVideos ограничен шестью и пропускает элементы без трека", async () => {
    const many = [
      { ...makeQueueItem("qi-no-track", "track-no"), track: undefined },
      ...Array.from({ length: 8 }, (_, index) =>
        makeQueueItem(`qi-${index}`, `track-${index}`)
      ),
    ];
    mocks.queueList.mockResolvedValue(ok(many));
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(9));
    await waitFor(() => expect(result.current.displayedVideos).toHaveLength(6));
    expect(result.current.displayedVideos[0]?.id).toBe("track-current");
    expect(result.current.displayedVideos.map(v => v.id)).not.toContain(
      "track-no"
    );
  });
});

describe("useSoundRequestPlayer: fetchHistory success=false и таймер громкости", () => {
  it("skip при success=false от истории логирует ошибку истории", async () => {
    const { result } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    await waitFor(() => expect(result.current.queue).toHaveLength(2));
    await waitFor(() => expect(result.current.history).toHaveLength(1));

    mocks.historyList.mockResolvedValueOnce({
      data: { success: false, message: "bad", data: [] },
    });
    await act(async () => {
      await result.current.handleSkip();
    });
    expect(console.error).toHaveBeenCalledWith(
      expect.stringContaining("API истории вернул success=false"),
      expect.anything()
    );
  });

  it("последнее значение громкости отправляется после завершения предыдущей отправки", async () => {
    let resolveFirst: ((value: unknown) => void) | null = null;
    mocks.send.mockImplementation((method: string, value: number) => {
      if (method === "SetVolume" && value === 60) {
        return new Promise(resolve => {
          resolveFirst = resolve;
        });
      }
      return Promise.resolve(
        method === "SetVolume"
          ? { volume: value, volumeRevision: 2 }
          : undefined
      );
    });
    const { result, unmount } = renderHook(() => useSoundRequestPlayer());
    await flush();
    await waitFor(() =>
      expect(usePlayerStore.getState().playerState).toBeTruthy()
    );
    mocks.send.mockClear();

    act(() => {
      result.current.handleVolumeChange(60);
      result.current.handleVolumeChange(70);
    });
    expect(usePlayerStore.getState().volume).toBe(70);
    expect(mocks.send).toHaveBeenCalledTimes(1);
    expect(mocks.send).toHaveBeenLastCalledWith("SetVolume", 60);

    await act(async () => {
      resolveFirst?.({ volume: 60, volumeRevision: 1 });
      await Promise.resolve();
    });
    await waitFor(() =>
      expect(mocks.send).toHaveBeenLastCalledWith("SetVolume", 70)
    );
    expect(mocks.send).toHaveBeenCalledTimes(2);
    expect(usePlayerStore.getState().volume).toBe(70);

    unmount();
  });
});
