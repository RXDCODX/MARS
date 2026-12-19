import { act, render, renderHook } from "@testing-library/react";
import type { ReactElement } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

// Режим ref мока: "video" — ref на DOM-узле (поведение по умолчанию);
// "internal" — объект с getInternalPlayer(), возвращающим media-элемент;
// "dom" — getInternalPlayer() возвращает null (resolveMediaElement падает
// в querySelector контейнера); "empty" — объект без getInternalPlayer и
// без media-элемента в контейнере (resolveMediaElement возвращает null).
const playerMode = vi.hoisted(() => ({ mode: "video" as string }));

vi.mock("react-player", async () => {
  const React = await import("react");
  return {
    default: React.forwardRef<unknown, { src?: string }>(
      function MockPlayer(props, ref) {
        const setRef = (node: unknown) => {
          if (!ref || typeof ref !== "object") return;
          const reference = ref as { current: unknown };
          if (!node) {
            reference.current = null;
          } else if (playerMode.mode === "internal") {
            reference.current = { getInternalPlayer: () => node };
          } else if (playerMode.mode === "dom") {
            reference.current = { getInternalPlayer: () => null };
          } else if (playerMode.mode === "empty") {
            reference.current = {};
          } else {
            reference.current = node;
          }
        };
        if (playerMode.mode === "empty") {
          return React.createElement("span", {
            ref: setRef as never,
            "data-src": props.src,
          });
        }
        return React.createElement("video", {
          ref: setRef as never,
          "data-src": props.src,
          preload: "metadata",
        });
      }
    ),
  };
});

import { PlayerStateStateEnum } from "@/shared/api";

import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import { useReactCustomPlayer } from "./useReactCustomPlayer";

const track = {
  url: "https://example.com/track.mp3",
  duration: "3:30",
} as never;

const baseParams = () => ({
  track,
  queueItemId: "q1",
  playerState: {
    state: PlayerStateStateEnum.Playing,
    isMuted: false,
    currentTrackProgress: "0:10",
  } as never,
  isMainPlayer: true,
  hasUserInteracted: true,
  localVolume: 50,
  playerView: { width: 320, height: 180, controls: false },
});

describe("useReactCustomPlayer", () => {
  beforeEach(() => {
    playerMode.mode = "video";
    useStreamOverlayStore.setState({
      playerState: {
        state: PlayerStateStateEnum.Paused,
        volume: 50,
      } as never,
      connection: { send: vi.fn().mockResolvedValue(undefined) } as never,
    });
  });

  it("создаёт элемент плеера и playbackInfo", () => {
    const { result } = renderHook(() => useReactCustomPlayer(baseParams()));
    expect(result.current.playbackInfo.isTrackPlaying).toBe(true);
    expect(result.current.playbackInfo.maxTrackTimeSeconds).toBe(210);
    expect(result.current.playerElement).not.toBeNull();
    const props = (
      result.current.playerElement as ReactElement<Record<string, unknown>>
    ).props;
    expect(props.playing).toBe(true);
    expect(props.volume).toBe(0.5);
  });

  it("ведомый плеер muted и не шлёт события в хаб", async () => {
    const send = vi.fn().mockResolvedValue(undefined);
    useStreamOverlayStore.setState({
      connection: { send } as never,
      playerState: {
        state: PlayerStateStateEnum.Playing,
        volume: 50,
      } as never,
    });
    const { result } = renderHook(() =>
      useReactCustomPlayer({ ...baseParams(), isMainPlayer: false })
    );
    const props = () =>
      (
        result.current.playerElement as ReactElement<
          Record<string, (...args: never[]) => void>
        >
      ).props;
    const rawProps = (
      result.current.playerElement as ReactElement<Record<string, unknown>>
    ).props;

    expect(rawProps.muted).toBe(true);
    expect(rawProps.playing).toBe(true);

    await act(async () => {
      props().onPlay?.();
      props().onProgress?.({ currentTarget: { currentTime: 42 } } as never);
      props().onPause?.();
    });

    expect(send).not.toHaveBeenCalled();
    expect(result.current.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("ведомый плеер синхронизирует позицию по состоянию хаба", async () => {
    useStreamOverlayStore.setState({
      playerState: {
        state: PlayerStateStateEnum.Paused,
        volume: 50,
        currentTrackProgress: "0:10",
      } as never,
    });
    function Harness() {
      const playerState = useStreamOverlayStore(state => state.playerState);
      const { playerContainerRef, playerElement } = useReactCustomPlayer({
        ...baseParams(),
        playerState: playerState as never,
        isMainPlayer: false,
      });
      return <div ref={playerContainerRef}>{playerElement}</div>;
    }

    const { container } = render(<Harness />);
    const video = container.querySelector("video") as HTMLVideoElement;
    await act(async () => {
      await Promise.resolve();
    });
    expect(video.currentTime).toBeCloseTo(10, 0);

    await act(async () => {
      useStreamOverlayStore.setState({
        playerState: {
          state: PlayerStateStateEnum.Paused,
          volume: 50,
          currentTrackProgress: "0:42",
        } as never,
      });
      await Promise.resolve();
    });
    expect(video.currentTime).toBeCloseTo(42, 0);
  });

  it("обрабатывает события плеера", async () => {
    const { result } = renderHook(() => useReactCustomPlayer(baseParams()));
    const props = () =>
      (
        result.current.playerElement as ReactElement<
          Record<string, (...args: never[]) => void>
        >
      ).props;

    await act(async () => {
      props().onPlay?.();
    });
    expect(result.current.playbackInfo.isTrackPlaying).toBe(true);

    await act(async () => {
      props().onPlaying?.();
    });
    await act(async () => {
      props().onWaiting?.();
    });
    // во время буферизации пауза игнорируется
    await act(async () => {
      props().onPause?.();
    });
    await act(async () => {
      props().onStart?.();
    });
    await act(async () => {
      props().onProgress?.({
        currentTarget: { currentTime: 42 },
      } as never);
    });
    expect(result.current.playbackInfo.currentSecondProgress).toBe(42);

    await act(async () => {
      props().onEnded?.();
    });
    expect(result.current.playbackInfo.isTrackPlaying).toBe(false);

    await act(async () => {
      props().onError?.();
    });
    await act(async () => {
      props().onReady?.();
    });
  });

  it("регистрирует получатель времени только для главного плеера и снимает при размонтировании", async () => {
    let capturedProps: Record<string, (...args: never[]) => void> | null = null;
    function Harness() {
      const { playerContainerRef, playerElement } =
        useReactCustomPlayer(baseParams());
      if (playerElement) {
        capturedProps = playerElement.props as Record<
          string,
          (...args: never[]) => void
        >;
      }
      return <div ref={playerContainerRef}>{playerElement}</div>;
    }
    const { container, unmount } = render(<Harness />);
    const video = container.querySelector("video") as HTMLVideoElement;

    await act(async () => {
      capturedProps?.onReady?.();
    });

    const getter = useStreamOverlayStore.getState().getCurrentTimeRef;
    expect(getter).toBeTruthy();
    video.currentTime = 7;
    expect(getter?.()).toBe(7);

    // volumechange на media-элементе уходит в стор как ручная громкость.
    video.volume = 0.4;
    await act(async () => {
      video.dispatchEvent(new Event("volumechange"));
    });
    expect(useStreamOverlayStore.getState().isVolumeManuallyChanged).toBe(true);
    expect(useStreamOverlayStore.getState().localVolume).toBeCloseTo(40);

    unmount();
    expect(useStreamOverlayStore.getState().getCurrentTimeRef).toBeNull();
  });

  it("пауза в окне подавления не синхронизируется, после окна — синхронизируется", async () => {
    const send = vi.fn().mockResolvedValue(undefined);
    useStreamOverlayStore.setState({
      connection: { send } as never,
      playerState: {
        state: PlayerStateStateEnum.Paused,
        volume: 50,
      } as never,
    });
    const nowSpy = vi.spyOn(Date, "now").mockReturnValue(1000);
    try {
      const { result } = renderHook(() =>
        useReactCustomPlayer({ ...baseParams(), pauseSuppressionMs: 10_000 })
      );
      const props = () =>
        (
          result.current.playerElement as ReactElement<
            Record<string, (...args: never[]) => void>
          >
        ).props;

      await act(async () => {
        props().onPlay?.();
      });
      expect(useStreamOverlayStore.getState().playerState?.state).toBe(
        PlayerStateStateEnum.Playing
      );

      // Внутри окна подавления (1000 < 11000) пауза не уходит в стор.
      await act(async () => {
        props().onPause?.();
      });
      expect(useStreamOverlayStore.getState().playerState?.state).toBe(
        PlayerStateStateEnum.Playing
      );

      nowSpy.mockReturnValue(20_000);
      await act(async () => {
        props().onPause?.();
      });
      expect(useStreamOverlayStore.getState().playerState?.state).toBe(
        PlayerStateStateEnum.Paused
      );
    } finally {
      nowSpy.mockRestore();
    }
  });

  it("waiting -> playing: пауза после playing снова работает", async () => {
    useStreamOverlayStore.setState({
      playerState: {
        state: PlayerStateStateEnum.Paused,
        volume: 50,
      } as never,
    });
    const nowSpy = vi.spyOn(Date, "now").mockReturnValue(1000);
    try {
      const { result } = renderHook(() =>
        useReactCustomPlayer({ ...baseParams(), pauseSuppressionMs: 100 })
      );
      const props = () =>
        (
          result.current.playerElement as ReactElement<
            Record<string, (...args: never[]) => void>
          >
        ).props;

      await act(async () => {
        props().onWaiting?.();
      });
      await act(async () => {
        props().onPause?.();
      });
      // Буферизация ещё активна: пауза проигнорирована целиком.
      expect(useStreamOverlayStore.getState().playerState?.state).toBe(
        PlayerStateStateEnum.Paused
      );

      await act(async () => {
        props().onPlaying?.();
      });
      expect(useStreamOverlayStore.getState().playerState?.state).toBe(
        PlayerStateStateEnum.Playing
      );

      nowSpy.mockReturnValue(5000);
      await act(async () => {
        props().onPause?.();
      });
      expect(useStreamOverlayStore.getState().playerState?.state).toBe(
        PlayerStateStateEnum.Paused
      );
    } finally {
      nowSpy.mockRestore();
    }
  });

  it("не главный плеер: muted, не шлёт события в хаб и следует состоянию хаба", async () => {
    const send = vi.fn().mockResolvedValue(undefined);
    useStreamOverlayStore.setState({
      connection: { send } as never,
      playerState: {
        state: PlayerStateStateEnum.Paused,
        volume: 50,
      } as never,
      getCurrentTimeRef: null,
    });
    const { result } = renderHook(() =>
      useReactCustomPlayer({ ...baseParams(), isMainPlayer: false })
    );
    const props = () =>
      (
        result.current.playerElement as ReactElement<
          Record<string, (...args: never[]) => void>
        >
      ).props;

    expect(props().muted).toBe(true);
    // Получатель времени регистрирует только главный плеер.
    expect(useStreamOverlayStore.getState().getCurrentTimeRef).toBeNull();

    await act(async () => {
      props().onStart?.();
      props().onError?.();
      props().onPlay?.();
    });
    expect(send).not.toHaveBeenCalled();

    await act(async () => {
      props().onEnded?.();
    });
    expect(result.current.playbackInfo.isTrackPlaying).toBe(true);
    expect(send).not.toHaveBeenCalled();
  });

  it("рендерит video-элемент через мок ReactPlayer и применяет сохранённый прогресс", async () => {
    let capturedProps: Record<string, (...args: never[]) => void> | null = null;
    function Harness() {
      const { playerContainerRef, playerElement } =
        useReactCustomPlayer(baseParams());
      if (playerElement) {
        capturedProps = playerElement.props as Record<
          string,
          (...args: never[]) => void
        >;
      }
      return <div ref={playerContainerRef}>{playerElement}</div>;
    }
    const { container } = render(<Harness />);
    const video = container.querySelector("video") as HTMLVideoElement;
    expect(video).toBeTruthy();
    await act(async () => {
      capturedProps?.onReady?.();
    });
    expect(video.currentTime).toBe(10);
  });

  it("смена SignalR-состояния на рендере сбрасывает локальный override", async () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useReactCustomPlayer>[0]) =>
        useReactCustomPlayer(properties),
      { initialProps: baseParams() }
    );
    const props = () =>
      (
        result.current.playerElement as ReactElement<
          Record<string, (...args: never[]) => void>
        >
      ).props;

    await act(async () => {
      props().onPlay?.();
    });
    expect(result.current.playbackInfo.isTrackPlaying).toBe(true);

    rerender({
      ...baseParams(),
      playerState: {
        state: PlayerStateStateEnum.Paused,
        isMuted: false,
        currentTrackProgress: "0:10",
      } as never,
    });
    expect(result.current.playbackInfo.isTrackPlaying).toBe(false);

    rerender(baseParams());
    expect(result.current.playbackInfo.isTrackPlaying).toBe(true);
  });

  it("получатель времени возвращает 0 при отсутствующем ref плеера", () => {
    // playerElement не рендерится в DOM — playerReference остаётся null.
    renderHook(() => useReactCustomPlayer(baseParams()));

    const getter = useStreamOverlayStore.getState().getCurrentTimeRef;
    expect(getter).toBeTruthy();
    expect(getter?.()).toBe(0);
  });

  it("эхо программного изменения громкости не блокирует будущие обновления", async () => {
    playerMode.mode = "video";
    useStreamOverlayStore.setState({
      isVolumeManuallyChanged: false,
      localVolume: 50,
    });
    let capturedProps: Record<string, (...args: never[]) => void> | null = null;
    function Harness() {
      const { playerContainerRef, playerElement } =
        useReactCustomPlayer(baseParams());
      if (playerElement) {
        capturedProps = playerElement.props as Record<
          string,
          (...args: never[]) => void
        >;
      }
      return <div ref={playerContainerRef}>{playerElement}</div>;
    }
    const { container } = render(<Harness />);
    const video = container.querySelector("video") as HTMLVideoElement;

    await act(async () => {
      capturedProps?.onReady?.();
    });
    // Prop volume выставил 0.5; событие volumechange — эхо, не ручная правка.
    video.volume = 0.5;
    await act(async () => {
      video.dispatchEvent(new Event("volumechange"));
    });
    expect(useStreamOverlayStore.getState().isVolumeManuallyChanged).toBe(
      false
    );

    // Ручное изменение в самом media-элементе по-прежнему отслеживается.
    video.volume = 0.4;
    await act(async () => {
      video.dispatchEvent(new Event("volumechange"));
    });
    expect(useStreamOverlayStore.getState().localVolume).toBeCloseTo(40);
    expect(useStreamOverlayStore.getState().isVolumeManuallyChanged).toBe(true);
  });

  it("resolveMediaElement через getInternalPlayer и повторная настройка volume tracking", async () => {
    playerMode.mode = "internal";
    useStreamOverlayStore.setState({
      isVolumeManuallyChanged: false,
      localVolume: 100,
    });
    let capturedProps: Record<string, (...args: never[]) => void> | null = null;
    function Harness() {
      const { playerContainerRef, playerElement } =
        useReactCustomPlayer(baseParams());
      if (playerElement) {
        capturedProps = playerElement.props as Record<
          string,
          (...args: never[]) => void
        >;
      }
      return <div ref={playerContainerRef}>{playerElement}</div>;
    }
    const { container } = render(<Harness />);
    const video = container.querySelector("video") as HTMLVideoElement;

    await act(async () => {
      capturedProps?.onReady?.();
    });
    expect(video.currentTime).toBe(10);

    video.volume = 0.3;
    await act(async () => {
      video.dispatchEvent(new Event("volumechange"));
    });
    expect(useStreamOverlayStore.getState().localVolume).toBeCloseTo(30);

    // Второй onReady сперва снимает предыдущую подписку на volumechange.
    await act(async () => {
      capturedProps?.onReady?.();
    });
    video.volume = 0.6;
    await act(async () => {
      video.dispatchEvent(new Event("volumechange"));
    });
    expect(useStreamOverlayStore.getState().localVolume).toBeCloseTo(60);
  });

  it("resolveMediaElement падает в querySelector контейнера, когда getInternalPlayer пуст", async () => {
    playerMode.mode = "dom";
    let capturedProps: Record<string, (...args: never[]) => void> | null = null;
    function Harness() {
      const { playerContainerRef, playerElement } =
        useReactCustomPlayer(baseParams());
      if (playerElement) {
        capturedProps = playerElement.props as Record<
          string,
          (...args: never[]) => void
        >;
      }
      return <div ref={playerContainerRef}>{playerElement}</div>;
    }
    const { container } = render(<Harness />);
    const video = container.querySelector("video") as HTMLVideoElement;
    expect(video).toBeTruthy();

    await act(async () => {
      capturedProps?.onReady?.();
    });
    expect(video.currentTime).toBe(10);

    video.volume = 0.25;
    await act(async () => {
      video.dispatchEvent(new Event("volumechange"));
    });
    expect(useStreamOverlayStore.getState().localVolume).toBeCloseTo(25);
  });

  it("без media-элемента resolve возвращает null, onReady не падает, getter даёт 0", async () => {
    playerMode.mode = "empty";
    let capturedProps: Record<string, (...args: never[]) => void> | null = null;
    function Harness() {
      const { playerContainerRef, playerElement } =
        useReactCustomPlayer(baseParams());
      if (playerElement) {
        capturedProps = playerElement.props as Record<
          string,
          (...args: never[]) => void
        >;
      }
      return <div ref={playerContainerRef}>{playerElement}</div>;
    }
    const { container } = render(<Harness />);
    expect(container.querySelector("video")).toBeNull();

    await act(async () => {
      capturedProps?.onReady?.();
    });

    const getter = useStreamOverlayStore.getState().getCurrentTimeRef;
    expect(getter?.()).toBe(0);
  });

  it("pause до первого play синхронизируется в Paused", async () => {
    useStreamOverlayStore.setState({
      playerState: {
        state: PlayerStateStateEnum.Playing,
        volume: 50,
      } as never,
    });
    const { result } = renderHook(() => useReactCustomPlayer(baseParams()));
    const props = () =>
      (
        result.current.playerElement as ReactElement<
          Record<string, (...args: never[]) => void>
        >
      ).props;

    await act(async () => {
      props().onPause?.();
    });

    expect(useStreamOverlayStore.getState().playerState?.state).toBe(
      PlayerStateStateEnum.Paused
    );
    expect(result.current.playbackInfo.isTrackPlaying).toBe(false);
  });
});
