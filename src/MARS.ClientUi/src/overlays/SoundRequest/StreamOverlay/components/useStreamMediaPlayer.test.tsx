import { act, render } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Mock } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import type { StreamPlayerDebugApi } from "./playerDebug";
import {
  useStreamMediaPlayer,
  type UseStreamMediaPlayerParams,
} from "./useStreamMediaPlayer";

const baseTrack = {
  id: "track-1",
  url: "https://example.com/track.mp3",
  duration: "3:30",
} as never;

const baseParams = (
  overrides: Partial<UseStreamMediaPlayerParams> = {}
): UseStreamMediaPlayerParams => ({
  track: baseTrack,
  queueItemId: "q1",
  playerState: {
    state: PlayerStateStateEnum.Playing,
    isMuted: false,
    currentTrackProgress: "0:10",
    seekRevision: 1,
  } as never,
  isMainPlayer: true,
  localVolume: 50,
  playerView: { width: 320, height: 180 },
  ...overrides,
});

const flushPromises = async () => {
  await Promise.resolve();
  await Promise.resolve();
};

let latestResult: ReturnType<typeof useStreamMediaPlayer> | null = null;

function Harness({ params }: { params: UseStreamMediaPlayerParams }) {
  const result = useStreamMediaPlayer(params);
  latestResult = result;
  return <div ref={result.playerContainerRef} />;
}

const getVideo = (container: HTMLElement) =>
  container.querySelector("video") as HTMLVideoElement;

const dispatchMediaEvent = (video: HTMLVideoElement, type: string) => {
  video.dispatchEvent(new Event(type));
};

describe("useStreamMediaPlayer", () => {
  let playMock: Mock<(media: HTMLMediaElement) => Promise<void>>;
  let pauseMock: Mock<(media: HTMLMediaElement) => void>;
  let loadMock: Mock<() => void>;
  let sendMock: Mock<(method: string, ...args: unknown[]) => Promise<void>>;

  beforeEach(() => {
    latestResult = null;
    playMock = vi.fn<(media: HTMLMediaElement) => Promise<void>>(() =>
      Promise.resolve()
    );
    pauseMock = vi.fn<(media: HTMLMediaElement) => void>(() => {});
    loadMock = vi.fn<() => void>(() => {});
    sendMock = vi.fn<(method: string, ...args: unknown[]) => Promise<void>>(
      () => Promise.resolve()
    );
    vi.spyOn(HTMLMediaElement.prototype, "play").mockImplementation(function (
      this: HTMLMediaElement
    ) {
      return playMock(this);
    });
    vi.spyOn(HTMLMediaElement.prototype, "pause").mockImplementation(function (
      this: HTMLMediaElement
    ) {
      pauseMock(this);
    });
    vi.spyOn(HTMLMediaElement.prototype, "load").mockImplementation(loadMock);
    useStreamOverlayStore.setState({
      playerState: null,
      hasUserInteracted: true,
      currentProgressSeconds: 0,
      connection: { send: sendMock } as never,
      getCurrentTimeRef: null,
      localVolume: 100,
      isVolumeManuallyChanged: false,
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    useStreamOverlayStore.setState({
      playerState: null,
      connection: null,
      getCurrentTimeRef: null,
    });
  });

  it("играет по state Playing, отключает controls и сразу применяет позицию", async () => {
    await act(async () => {
      render(<Harness params={baseParams()} />);
      await flushPromises();
    });

    const video = getVideo(document.body);
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
    expect(latestResult?.playbackInfo.maxTrackTimeSeconds).toBe(210);
    expect(playMock).toHaveBeenCalled();
    expect(video.controls).toBe(false);
    expect(video.hasAttribute("controls")).toBe(false);
    expect(video.getAttribute("src")).toBe("https://example.com/track.mp3");
    expect(video.currentTime).toBe(10);
    expect(video.volume).toBeCloseTo(0.5, 2);
    expect(useStreamOverlayStore.getState().getCurrentTimeRef).toBeTruthy();
    expect(useStreamOverlayStore.getState().getCurrentTimeRef?.()).toBe(10);
  });

  it("ведомый плеер muted, играет по состоянию и не пишет события в хаб", async () => {
    sendMock.mockClear();
    const { container } = render(
      <Harness params={baseParams({ isMainPlayer: false })} />
    );
    await act(flushPromises);

    const video = getVideo(container);
    expect(video.muted).toBe(true);
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);

    await act(async () => {
      dispatchMediaEvent(video, "pause");
      dispatchMediaEvent(video, "play");
      dispatchMediaEvent(video, "ended");
      await flushPromises();
    });

    expect(sendMock).not.toHaveBeenCalled();
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("события media не меняют play/pause в сторе и хаб", async () => {
    const { container } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    sendMock.mockClear();
    playMock.mockClear();

    await act(async () => {
      dispatchMediaEvent(video, "play");
      dispatchMediaEvent(video, "pause");
      dispatchMediaEvent(video, "waiting");
      dispatchMediaEvent(video, "playing");
      await flushPromises();
    });

    const frontChanges = sendMock.mock.calls.filter(
      ([method]) => method === "FrontStateChange"
    );
    expect(frontChanges).toHaveLength(0);
    expect(sendMock).toHaveBeenCalledWith("Started", baseTrack);
    // Внутренняя пауза при Playing снова запускает media.
    expect(playMock).toHaveBeenCalled();
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("pause/resume сохраняет позицию и не применяет устаревший прогресс", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    expect(video.currentTime).toBe(10);

    video.currentTime = 42;
    pauseMock.mockClear();

    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Paused,
              isMuted: false,
              currentTrackProgress: "0:10",
              seekRevision: 1,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(pauseMock).toHaveBeenCalled();
    expect(video.currentTime).toBe(42);

    playMock.mockClear();
    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Playing,
              isMuted: false,
              currentTrackProgress: "0:10",
              seekRevision: 1,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(video.currentTime).toBe(42);
    expect(playMock).toHaveBeenCalled();
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("пауза и возобновление не пересоздают элемент, не меняют src и не вызывают load()", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    const source = video.getAttribute("src");
    video.currentTime = 42;
    playMock.mockClear();
    pauseMock.mockClear();
    loadMock.mockClear();

    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Paused,
              isMuted: false,
              currentTrackProgress: "0:10",
              seekRevision: 1,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(getVideo(container)).toBe(video);
    expect(video.isConnected).toBe(true);
    expect(video.getAttribute("src")).toBe(source);
    expect(video.currentTime).toBe(42);
    expect(pauseMock).toHaveBeenCalled();
    expect(playMock).not.toHaveBeenCalled();
    expect(loadMock).not.toHaveBeenCalled();

    playMock.mockClear();
    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Playing,
              isMuted: false,
              currentTrackProgress: "0:10",
              seekRevision: 1,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(getVideo(container)).toBe(video);
    expect(video.getAttribute("src")).toBe(source);
    expect(video.currentTime).toBe(42);
    expect(playMock).toHaveBeenCalled();
    expect(loadMock).not.toHaveBeenCalled();
  });

  it("периодический прогресс не двигает currentTime, seekRevision двигает и сохраняет Playing", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    video.currentTime = 20;

    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Playing,
              isMuted: false,
              currentTrackProgress: "0:25",
              seekRevision: 1,
            } as never,
          })}
        />
      );
      await flushPromises();
    });
    expect(video.currentTime).toBe(20);

    playMock.mockClear();
    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Playing,
              isMuted: false,
              currentTrackProgress: "1:00",
              seekRevision: 2,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(video.currentTime).toBe(60);
    expect(playMock).toHaveBeenCalled();
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("смена трека применяет стартовую позицию нового трека", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    expect(getVideo(container).currentTime).toBe(10);

    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            queueItemId: "q2",
            track: {
              id: "track-2",
              url: "https://example.com/track-2.mp3",
              duration: "3:30",
            } as never,
            playerState: {
              state: PlayerStateStateEnum.Playing,
              isMuted: false,
              currentTrackProgress: "0:00",
              seekRevision: 3,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    const video = getVideo(container);
    expect(video.getAttribute("src")).toBe("https://example.com/track-2.mp3");
    expect(video.currentTime).toBe(0);
  });

  it("сохранённый прогресс применяется один раз, пока нет новой версии seek", async () => {
    const { container, rerender } = render(
      <Harness
        params={baseParams({
          playerState: {
            state: PlayerStateStateEnum.Paused,
            isMuted: false,
            currentTrackProgress: "0:10",
            seekRevision: 5,
          } as never,
        })}
      />
    );
    await act(flushPromises);
    const video = getVideo(container);
    expect(video.currentTime).toBe(10);
    video.currentTime = 12;

    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Paused,
              isMuted: false,
              currentTrackProgress: "0:30",
              seekRevision: 5,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(video.currentTime).toBe(12);
  });

  it("при NotAllowedError переходит в локальный muted-fallback и возвращает звук по жесту", async () => {
    playMock.mockImplementation((media: HTMLMediaElement) =>
      media.muted
        ? Promise.resolve()
        : Promise.reject(
            Object.assign(new Error("play() failed"), {
              name: "NotAllowedError",
            })
          )
    );

    const { container } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    await act(flushPromises);
    await act(flushPromises);

    const video = getVideo(container);
    expect(video.muted).toBe(true);
    const frontChanges = sendMock.mock.calls.filter(
      ([method]) => method === "FrontStateChange"
    );
    expect(frontChanges).toHaveLength(0);

    playMock.mockClear();
    playMock.mockImplementation(() => Promise.resolve());
    await act(async () => {
      document.dispatchEvent(new Event("pointerdown"));
      await flushPromises();
    });

    expect(video.muted).toBe(false);
    expect(playMock).toHaveBeenCalled();
  });

  it("переход в Paused отправляет точную позицию как TrackProgress", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    video.currentTime = 33.4;
    sendMock.mockClear();

    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Paused,
              isMuted: false,
              currentTrackProgress: "0:10",
              seekRevision: 1,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(sendMock).toHaveBeenCalledWith("TrackProgress", 33.4);
    expect(
      sendMock.mock.calls.some(([method]) => method === "FrontStateChange")
    ).toBe(false);
  });

  it("timeupdate главного плеера шлёт прогресс, ведомого — нет", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    sendMock.mockClear();

    await act(async () => {
      const video = getVideo(container);
      video.currentTime = 12.7;
      dispatchMediaEvent(video, "timeupdate");
      await flushPromises();
    });

    expect(sendMock).toHaveBeenCalledWith("TrackProgress", 12.7);

    sendMock.mockClear();
    await act(async () => {
      rerender(<Harness params={baseParams({ isMainPlayer: false })} />);
      await flushPromises();
    });
    await act(async () => {
      const video = getVideo(container);
      video.currentTime = 20;
      dispatchMediaEvent(video, "timeupdate");
      await flushPromises();
    });
    expect(sendMock).not.toHaveBeenCalled();
  });

  it("громкость из состояния применяется к media-элементу без пауз и повторов play", async () => {
    const { container, rerender } = render(
      <Harness params={baseParams({ localVolume: 50 })} />
    );
    await act(flushPromises);
    const video = getVideo(container);
    expect(video.volume).toBeCloseTo(0.5, 2);
    pauseMock.mockClear();
    playMock.mockClear();

    await act(async () => {
      rerender(<Harness params={baseParams({ localVolume: 75 })} />);
      await flushPromises();
    });
    expect(video.volume).toBeCloseTo(0.75, 2);
    expect(pauseMock).not.toHaveBeenCalled();
    expect(playMock).not.toHaveBeenCalled();
  });

  it("изменение localVolume в сторе сразу применяется к media-элементу", async () => {
    const { container } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    expect(video.volume).toBeCloseTo(0.5, 2);
    playMock.mockClear();
    pauseMock.mockClear();

    await act(async () => {
      useStreamOverlayStore.setState({ localVolume: 25 });
      await flushPromises();
    });

    expect(video.volume).toBeCloseTo(0.25, 2);
    expect(playMock).not.toHaveBeenCalled();
    expect(pauseMock).not.toHaveBeenCalled();
  });

  it("частые обновления прогресса не пересоздают элемент и не трогают media", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    const source = video.getAttribute("src");
    pauseMock.mockClear();
    playMock.mockClear();
    loadMock.mockClear();

    await act(async () => {
      rerender(
        <Harness
          params={baseParams({
            playerState: {
              state: PlayerStateStateEnum.Playing,
              isMuted: false,
              currentTrackProgress: "0:25",
              seekRevision: 1,
            } as never,
          })}
        />
      );
      await flushPromises();
    });

    expect(getVideo(container)).toBe(video);
    expect(video.getAttribute("src")).toBe(source);
    expect(video.isConnected).toBe(true);
    expect(pauseMock).not.toHaveBeenCalled();
    expect(playMock).not.toHaveBeenCalled();
    expect(loadMock).not.toHaveBeenCalled();
  });

  it("ожидание медиакеша не запускает загрузку и не вешает play", async () => {
    const waitingTrack = {
      id: "track-wait",
      url: "https://www.youtube.com/watch?v=wait",
      videoId: "wait",
      cacheStatus: "downloading",
      duration: "3:30",
    } as never;

    const { container } = render(
      <Harness
        params={baseParams({
          track: waitingTrack,
          playerState: {
            state: PlayerStateStateEnum.Playing,
            isMuted: false,
            currentTrackProgress: "0:00",
            seekRevision: 1,
          } as never,
        })}
      />
    );
    await act(flushPromises);

    const video = getVideo(container);
    expect(latestResult?.playbackInfo.isWaitingForCache).toBe(true);
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(false);
    expect(video.hasAttribute("src")).toBe(false);
    expect(playMock).not.toHaveBeenCalled();
  });

  it("loadedmetadata и canplay при Playing снова запускают media", async () => {
    const { container } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    const video = getVideo(container);
    playMock.mockClear();

    await act(async () => {
      dispatchMediaEvent(video, "loadedmetadata");
      await flushPromises();
    });
    expect(playMock).toHaveBeenCalledTimes(1);

    playMock.mockClear();
    await act(async () => {
      dispatchMediaEvent(video, "canplay");
      await flushPromises();
    });
    expect(playMock).toHaveBeenCalledTimes(1);
  });

  it("событие error сообщает об ошибке только главного плеера", async () => {
    const { container, rerender } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    sendMock.mockClear();

    await act(async () => {
      dispatchMediaEvent(getVideo(container), "error");
      await flushPromises();
    });
    expect(sendMock).toHaveBeenCalledWith("ErrorPlaying", baseTrack);

    sendMock.mockClear();
    await act(async () => {
      rerender(<Harness params={baseParams({ isMainPlayer: false })} />);
      await flushPromises();
    });
    await act(async () => {
      dispatchMediaEvent(getVideo(container), "error");
      await flushPromises();
    });
    expect(sendMock).not.toHaveBeenCalled();
  });

  it("onEnded сообщает о конце трека, не меняя state, и не перезапускает media", async () => {
    const { container } = render(<Harness params={baseParams()} />);
    await act(flushPromises);
    sendMock.mockClear();
    playMock.mockClear();
    const video = getVideo(container);

    await act(async () => {
      Object.defineProperty(video, "ended", {
        configurable: true,
        value: true,
      });
      dispatchMediaEvent(video, "ended");
      dispatchMediaEvent(video, "pause");
      await flushPromises();
    });

    expect(sendMock).toHaveBeenCalledWith("Ended", baseTrack);
    expect(playMock).not.toHaveBeenCalled();
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("подробная диагностика пишет факты в консоль и window.__srPlayerDebug", async () => {
    localStorage.setItem("mars:sr-player-debug", "1");
    const info = vi.spyOn(console, "info").mockImplementation(() => {});
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    const error = vi.spyOn(console, "error").mockImplementation(() => {});
    const windowWithDebug = window as Window & {
      __srPlayerDebug?: StreamPlayerDebugApi;
    };

    try {
      const { unmount } = render(<Harness params={baseParams()} />);
      await act(flushPromises);

      const api = windowWithDebug.__srPlayerDebug;
      expect(api).toBeTruthy();
      const snapshot = api?.snapshot() as {
        entries: Array<{ type: string }>;
      };
      const types = snapshot.entries.map(entry => entry.type);
      expect(types).toContain("session:start");
      expect(types).toContain("engine:attach");
      expect(types).toContain("source:load");
      expect(types).toContain("state:playing");
      expect(info).toHaveBeenCalledWith(expect.stringContaining("[SRPlayer]"));

      unmount();
      expect(windowWithDebug.__srPlayerDebug).toBeUndefined();
    } finally {
      localStorage.removeItem("mars:sr-player-debug");
      info.mockRestore();
      warn.mockRestore();
      error.mockRestore();
    }
  });
});
