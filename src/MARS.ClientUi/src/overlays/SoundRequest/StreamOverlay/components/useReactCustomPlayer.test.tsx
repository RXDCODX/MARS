import { act, render, renderHook } from "@testing-library/react";
import type { ReactElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Mock } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";

import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import {
  useReactCustomPlayer,
  type UseReactCustomPlayerParams,
} from "./useReactCustomPlayer";

const baseTrack = {
  id: "track-1",
  url: "https://example.com/track.mp3",
  duration: "3:30",
} as never;

const baseParams = (
  overrides: Partial<UseReactCustomPlayerParams> = {}
): UseReactCustomPlayerParams => ({
  track: baseTrack,
  queueItemId: "q1",
  playerState: {
    state: PlayerStateStateEnum.Playing,
    isMuted: false,
    currentTrackProgress: "0:10",
    seekRevision: 1,
  } as never,
  isMainPlayer: true,
  hasUserInteracted: true,
  localVolume: 50,
  playerView: { width: 320, height: 180 },
  ...overrides,
});

const flushPromises = async () => {
  await Promise.resolve();
  await Promise.resolve();
};

let latestResult: ReturnType<typeof useReactCustomPlayer> | null = null;

function Harness({ params }: { params: UseReactCustomPlayerParams }) {
  const result = useReactCustomPlayer(params);
  latestResult = result;
  return (
    <div ref={result.playerContainerRef}>
      {result.playerElement as ReactElement}
    </div>
  );
}

type PlayerHandler = (...args: never[]) => void;

interface PlayerElementProps {
  muted?: boolean;
  controls?: boolean;
  playing?: boolean;
  onProgress?: PlayerHandler;
  onPause?: PlayerHandler;
  onPlay?: PlayerHandler;
  onWaiting?: PlayerHandler;
  onPlaying?: PlayerHandler;
  onEnded?: PlayerHandler;
  onReady?: PlayerHandler;
}

const playerProps = () =>
  (latestResult?.playerElement as ReactElement<PlayerElementProps>).props;

const getVideo = (container: HTMLElement) =>
  container.querySelector("video") as HTMLVideoElement;

describe("useReactCustomPlayer", () => {
  let playMock: Mock<(media: HTMLMediaElement) => Promise<void>>;
  let pauseMock: Mock<(media: HTMLMediaElement) => void>;
  let sendMock: Mock<(method: string, ...args: unknown[]) => Promise<void>>;

  beforeEach(() => {
    latestResult = null;
    playMock = vi.fn<(media: HTMLMediaElement) => Promise<void>>(() =>
      Promise.resolve()
    );
    pauseMock = vi.fn<(media: HTMLMediaElement) => void>(() => {});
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

  it("играет по state Playing, отключает controls и не передаёт playing в ReactPlayer", async () => {
    await act(async () => {
      render(<Harness params={baseParams()} />);
      await flushPromises();
    });

    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
    expect(latestResult?.playbackInfo.maxTrackTimeSeconds).toBe(210);
    expect(playMock).toHaveBeenCalled();
    expect(playerProps().controls).toBe(false);
    expect(playerProps().playing).toBeUndefined();
    expect(playerProps().onProgress).toBeUndefined();
    expect(useStreamOverlayStore.getState().getCurrentTimeRef).toBeTruthy();
    expect(useStreamOverlayStore.getState().getCurrentTimeRef?.()).toBe(10);
  });

  it("ведомый плеер muted, играет по состоянию и не пишет play/pause/прогресс в хаб", async () => {
    sendMock.mockClear();
    await act(async () => {
      render(<Harness params={baseParams({ isMainPlayer: false })} />);
      await flushPromises();
    });

    expect(playerProps().muted).toBe(true);
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);

    await act(async () => {
      playerProps().onPause?.();
      playerProps().onPlay?.();
      playerProps().onEnded?.();
      await flushPromises();
    });

    expect(sendMock).not.toHaveBeenCalled();
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("события media не меняют play/pause в сторе и хаб", async () => {
    await act(async () => {
      render(<Harness params={baseParams()} />);
      await flushPromises();
    });
    sendMock.mockClear();
    playMock.mockClear();

    await act(async () => {
      playerProps().onPlay?.();
      playerProps().onPause?.();
      playerProps().onWaiting?.();
      playerProps().onPlaying?.();
      await flushPromises();
    });

    const frontChanges = sendMock.mock.calls.filter(
      ([method]) => method === "FrontStateChange"
    );
    expect(frontChanges).toHaveLength(0);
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
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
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

    expect(getVideo(container).currentTime).toBe(0);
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

    const video = getVideo(container);
    expect(video.muted).toBe(true);
    expect(playerProps().muted).toBe(true);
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

    expect(playerProps().muted).toBe(false);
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
      video.dispatchEvent(new Event("timeupdate"));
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
      video.dispatchEvent(new Event("timeupdate"));
      await flushPromises();
    });
    expect(sendMock).not.toHaveBeenCalled();
  });

  it("громкость из состояния применяется к media-элементу", async () => {
    const { container, rerender } = render(
      <Harness params={baseParams({ localVolume: 50 })} />
    );
    await act(flushPromises);
    const video = getVideo(container);
    expect(video.volume).toBeCloseTo(0.5, 2);
    pauseMock.mockClear();

    await act(async () => {
      rerender(<Harness params={baseParams({ localVolume: 75 })} />);
      await flushPromises();
    });
    expect(video.volume).toBeCloseTo(0.75, 2);
    expect(pauseMock).not.toHaveBeenCalled();
  });

  it("частые обновления прогресса не пересоздают элемент плеера", () => {
    const { result, rerender } = renderHook(
      (params: UseReactCustomPlayerParams) => useReactCustomPlayer(params),
      { initialProps: baseParams() }
    );
    const firstElement = result.current.playerElement;
    pauseMock.mockClear();

    rerender(
      baseParams({
        track: {
          id: "track-1",
          url: "https://example.com/track.mp3",
          duration: "3:30",
        } as never,
        playerState: {
          state: PlayerStateStateEnum.Playing,
          isMuted: false,
          currentTrackProgress: "0:25",
          seekRevision: 1,
        } as never,
      })
    );

    expect(result.current.playerElement).toBe(firstElement);
    expect(pauseMock).not.toHaveBeenCalled();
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
      playerProps().onEnded?.();
      playerProps().onPause?.();
      await flushPromises();
    });

    expect(sendMock).toHaveBeenCalledWith("Ended", baseTrack);
    expect(playMock).not.toHaveBeenCalled();
    expect(latestResult?.playbackInfo.isTrackPlaying).toBe(true);
  });
});
