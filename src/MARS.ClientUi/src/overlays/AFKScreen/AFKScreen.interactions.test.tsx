import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const readiness = vi.hoisted(() => ({
  ensure: vi.fn(),
}));

vi.mock("./youtubeApi", () => ({
  ensureYouTubeApiAsync: readiness.ensure,
}));

import AFKScreen from "./AFKScreen";

interface PlayerInstance {
  destroy: ReturnType<typeof vi.fn>;
  loadPlaylist: ReturnType<typeof vi.fn>;
  nextVideo: ReturnType<typeof vi.fn>;
  setShuffle: ReturnType<typeof vi.fn>;
  unMute: ReturnType<typeof vi.fn>;
}

interface PlayerEvents {
  onReady?: (event: { target: PlayerInstance }) => void;
  onStateChange?: (event: { target: PlayerInstance; data: number }) => void;
  onError?: (event: { target: PlayerInstance; data: number }) => void;
}

let instances: PlayerInstance[] = [];
let capturedEvents: PlayerEvents | undefined;
let playerOptions: unknown;

function installPlayer() {
  (globalThis as { YT?: unknown }).YT = {
    Player: function PlayerStub(
      _element: HTMLElement,
      options: { events?: PlayerEvents }
    ) {
      playerOptions = options;
      capturedEvents = options.events;
      const instance: PlayerInstance = {
        destroy: vi.fn(),
        loadPlaylist: vi.fn(),
        nextVideo: vi.fn(),
        setShuffle: vi.fn(),
        unMute: vi.fn(),
      };
      instances.push(instance);
      return instance;
    },
    PlayerState: { ENDED: 0 },
  };
}

async function flushReady() {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
  });
}

beforeEach(() => {
  instances = [];
  capturedEvents = undefined;
  playerOptions = undefined;
  readiness.ensure.mockReset();
  readiness.ensure.mockResolvedValue("ready");
  installPlayer();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
  delete (globalThis as { YT?: unknown }).YT;
});

describe("AFKScreen player interactions", () => {
  it("creates the player muted-autoplay and loads a shuffled playlist on ready", async () => {
    render(<AFKScreen />);
    await flushReady();

    expect(readiness.ensure).toHaveBeenCalledTimes(1);
    expect(instances).toHaveLength(1);
    expect(playerOptions).toMatchObject({
      height: "100%",
      width: "100%",
      playerVars: { autoplay: 1, playsinline: 1, mute: 1 },
    });

    const player = instances[0]!;
    act(() => capturedEvents?.onReady?.({ target: player }));

    expect(player.loadPlaylist).toHaveBeenCalledWith(
      expect.objectContaining({
        listType: "playlist",
        list: "PLB6r_8YDnipME_VANRWiiBgI9-rabmmL1",
      })
    );
    const call = player.loadPlaylist.mock.calls[0]?.[0] as {
      index: number;
      startSeconds: number;
    };
    expect(call.index).toBeGreaterThanOrEqual(0);
    expect(call.index).toBeLessThan(200);
    expect(call.startSeconds).toBeGreaterThanOrEqual(0);
    expect(call.startSeconds).toBeLessThan(60);
    expect(player.setShuffle).toHaveBeenCalledWith(true);
  });

  it("advances to the next video only when playback ENDED", async () => {
    render(<AFKScreen />);
    await flushReady();
    const player = instances[0]!;

    act(() => capturedEvents?.onStateChange?.({ target: player, data: 1 }));
    expect(player.nextVideo).not.toHaveBeenCalled();

    act(() => capturedEvents?.onStateChange?.({ target: player, data: 0 }));
    expect(player.nextVideo).toHaveBeenCalledTimes(1);
  });

  it("unmutes on the first click while muted and ignores later clicks", async () => {
    render(<AFKScreen />);
    await flushReady();
    const player = instances[0]!;
    const container = screen.getByTestId("obs-afk-screen");

    fireEvent.click(container);
    expect(player.unMute).toHaveBeenCalledTimes(1);

    fireEvent.click(container);
    expect(player.unMute).toHaveBeenCalledTimes(1);
  });

  it("ignores clicks before the player exists", async () => {
    readiness.ensure.mockReturnValue(new Promise(() => {}));
    render(<AFKScreen />);

    expect(screen.getByTestId("obs-afk-screen")).toBeTruthy();
    expect(() =>
      fireEvent.click(screen.getByTestId("obs-afk-screen"))
    ).not.toThrow();
    expect(instances).toHaveLength(0);
  });

  it("shows the error UI when the API is unavailable or rejects", async () => {
    readiness.ensure.mockResolvedValue("unavailable");
    const { unmount } = render(<AFKScreen />);
    await flushReady();

    expect(screen.getByTestId("status-error")).toBeTruthy();
    expect(screen.getByText("Ошибка загрузки видео")).toBeTruthy();
    expect(instances).toHaveLength(0);
    unmount();

    readiness.ensure.mockRejectedValue(new Error("script failed"));
    render(<AFKScreen />);
    await flushReady();

    await waitFor(() => {
      expect(screen.getByTestId("status-error")).toBeTruthy();
    });
  });

  it("retries after a player error: reloads playlist, shuffles, and the retry button reloads too", async () => {
    vi.useFakeTimers();
    render(<AFKScreen />);
    await act(async () => {
      await Promise.resolve();
    });
    const player = instances[0]!;

    act(() => capturedEvents?.onError?.({ target: player, data: 101 }));
    expect(screen.getByTestId("status-error")).toBeTruthy();

    act(() => vi.advanceTimersByTime(2000));
    expect(player.loadPlaylist).toHaveBeenCalledTimes(1);

    act(() => vi.advanceTimersByTime(1000));
    expect(player.setShuffle).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByTestId("button-retry"));
    expect(player.loadPlaylist).toHaveBeenCalledTimes(2);
    expect(screen.queryByTestId("status-error")).toBeNull();

    // The retry click also bubbles to the container unmute handler, which
    // re-creates the player; the delayed shuffle lands on the new instance.
    await act(async () => {
      await Promise.resolve();
    });
    act(() => vi.advanceTimersByTime(1000));
    expect(instances[1]?.setShuffle).toHaveBeenCalledTimes(1);
  });

  it("does nothing on the error-recovery timer when the player was destroyed meanwhile", async () => {
    vi.useFakeTimers();
    const { unmount } = render(<AFKScreen />);
    await act(async () => {
      await Promise.resolve();
    });
    const player = instances[0]!;

    act(() => capturedEvents?.onError?.({ target: player, data: 101 }));
    unmount();
    expect(player.destroy).toHaveBeenCalledTimes(1);

    act(() => vi.advanceTimersByTime(5000));
    expect(player.loadPlaylist).not.toHaveBeenCalled();
  });

  it("destroys the player on unmount", async () => {
    const { unmount } = render(<AFKScreen />);
    await flushReady();
    const player = instances[0]!;

    unmount();
    expect(player.destroy).toHaveBeenCalledTimes(1);
  });
});
