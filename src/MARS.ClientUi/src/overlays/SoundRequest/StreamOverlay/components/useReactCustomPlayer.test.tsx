import { act, render, renderHook } from "@testing-library/react";
import type { ReactElement } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("react-player", async () => {
  const React = await import("react");
  return {
    default: React.forwardRef<unknown, { src?: string }>(
      function MockPlayer(props, ref) {
        return React.createElement("video", {
          ref: ref as never,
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
});
