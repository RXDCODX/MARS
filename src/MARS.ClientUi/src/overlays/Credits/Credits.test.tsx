import { createElement, forwardRef } from "react";
import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import Credits from "./Credits";
import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import { buildOverlayBusHandlers } from "@/shared/api/realtime/overlayEventBus";
import { setOverlayAdapter } from "@/shared/api/realtime/overlayHub";

vi.mock("./music/Somnus.mp3", () => ({ default: "somnus.mp3" }));
vi.mock("./music/The Terminator Soundtrack - Main Theme.mp3", () => ({
  default: "terminator.mp3",
}));
vi.mock("./music/Bitter Sweet Symphony (Remastered 2016).mp3", () => ({
  default: "bitter.mp3",
}));
const mocks = vi.hoisted(() => ({
  viewers: vi.fn(),
  streamer: vi.fn(),
  invoke: vi.fn(),
  controls: {
    set: vi.fn(),
    start: vi.fn(),
    stop: vi.fn(),
  },
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  return {
    ...actual,
    RxdcodxViewers: class {
      rxdcodxViewersAllList = mocks.viewers;
    },
    TwitchUsers: class {
      twitchUsersStreamerList = mocks.streamer;
    },
  };
});

vi.mock("@/shared/api/realtime/useOverlayHubInvoke", () => ({
  useOverlayHubInvoke: () => mocks.invoke,
}));

vi.mock("@/components/ElectricBorderLegacy", () => ({
  default: ({ children }: { children?: unknown }) =>
    createElement("div", { "data-testid": "electric-border" }, children as any),
}));

vi.mock("@/components/ReactBitsBackgroundsLegacy/registry", () => ({
  allReactBitsBackgroundNames: ["LightPillar"],
  reactBitsBackgroundComponentRegistry: {
    LightPillar: () => null,
  },
}));

vi.mock("framer-motion", () => {
  const MotionDiv = forwardRef(
    (props: Record<string, unknown>, ref: unknown) => {
      const { animate, initial, ...rest } = props;
      return createElement("div", { ...rest, ref });
    }
  );

  return {
    motion: { div: MotionDiv },
    useAnimationControls: () => mocks.controls,
  };
});

type Deferred<T> = {
  promise: Promise<T>;
  resolve: (value: T) => void;
  reject: (reason?: unknown) => void;
};

function deferred<T>(): Deferred<T> {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

const ok = <T,>(data: T) => ({
  data: { success: true, result: data, data },
});

const streamerFixture = {
  displayName: "Rxdcodx",
  profileImageUrl: "https://example.test/rxdcodx.png",
  chatColor: "#9146FF",
};

async function flushMicrotasks() {
  for (let index = 0; index < 10; index += 1) {
    await act(async () => {
      await Promise.resolve();
    });
  }
}

async function startCredits() {
  const adapter = new FakeHubAdapter();
  adapter.connect(buildOverlayBusHandlers());
  setOverlayAdapter(adapter);

  render(createElement(Credits));
  for (
    let index = 0;
    index < 10 && adapter.subscriberCount("Credits") === 0;
    index += 1
  ) {
    await flushMicrotasks();
  }

  await act(async () => {
    adapter.emit("Credits");
  });
  await flushMicrotasks();

  return adapter;
}

describe("Credits behavior", () => {
  let frames: FrameRequestCallback[];

  beforeEach(() => {
    localStorage.clear();
    frames = [];

    mocks.viewers.mockResolvedValue(ok([]));
    mocks.controls.set.mockResolvedValue(undefined);
    mocks.controls.start.mockResolvedValue(undefined);
    mocks.controls.stop.mockResolvedValue(undefined);

    vi.spyOn(HTMLMediaElement.prototype, "play").mockResolvedValue(undefined);
    vi.spyOn(HTMLMediaElement.prototype, "pause").mockImplementation(() => {});

    class FakeAudioContext {
      currentTime = 0;
      destination = {};

      createGain() {
        return {
          gain: {
            value: 1,
            setValueAtTime: vi.fn(),
            cancelScheduledValues: vi.fn(),
            exponentialRampToValueAtTime: vi.fn(),
          },
          connect: vi.fn(),
          disconnect: vi.fn(),
        };
      }

      createMediaElementSource() {
        return { connect: vi.fn(), disconnect: vi.fn() };
      }
    }

    vi.stubGlobal("AudioContext", FakeAudioContext);
    vi.stubGlobal("webkitAudioContext", FakeAudioContext);
    vi.stubGlobal("requestAnimationFrame", (callback: FrameRequestCallback) => {
      callback(0);
      return 1;
    });

    Object.defineProperty(HTMLImageElement.prototype, "complete", {
      configurable: true,
      get: () => true,
    });

    vi.useFakeTimers();
  });

  afterEach(async () => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  async function flushAnimationFrames() {
    for (let index = 0; index < 4 && frames.length > 0; index += 1) {
      const callbacks = frames.splice(0);
      await act(async () => {
        callbacks.forEach(callback => callback(0));
        await Promise.resolve();
      });
    }
  }

  it("mounts the streamer avatar before scrolling starts", async () => {
    const pendingStreamer = deferred<ReturnType<typeof ok>>();

    mocks.streamer.mockReturnValue(pendingStreamer.promise);

    await startCredits();

    expect(mocks.viewers).toHaveBeenCalled();
    expect(mocks.streamer).toHaveBeenCalled();
    expect(screen.queryByTestId("img-streamer-avatar")).toBeNull();

    pendingStreamer.resolve(ok(streamerFixture));
    await flushMicrotasks();

    expect(screen.getByTestId("img-streamer-avatar").getAttribute("src")).toBe(
      streamerFixture.profileImageUrl
    );
    expect(screen.getByTestId("img-streamer-avatar").getAttribute("alt")).toBe(
      streamerFixture.displayName
    );
    expect(screen.getByTestId("text-streamer-name").textContent).toBe(
      "RXDCODX"
    );

    let avatarPresentAtStart = false;
    mocks.controls.start.mockImplementation(() => {
      avatarPresentAtStart =
        screen.queryByTestId("img-streamer-avatar") !== null;
      return Promise.resolve();
    });

    await act(async () => {
      await vi.runAllTimersAsync();
    });
    await flushAnimationFrames();

    expect(mocks.controls.start).toHaveBeenCalledTimes(1);
    expect(avatarPresentAtStart).toBe(true);
  });

  it("shows the text fallback and no broken avatar when the streamer request fails", async () => {
    const consoleError = vi
      .spyOn(console, "error")
      .mockImplementation(() => {});

    mocks.streamer.mockRejectedValue(new Error("network down"));

    await startCredits();
    await flushMicrotasks();

    expect(screen.queryByTestId("img-streamer-avatar")).toBeNull();
    expect(screen.queryByTestId("credits-streamer-section")).toBeNull();
    expect(screen.getByText("TWITCH.TV/RXDCODX")).toBeTruthy();
    expect(screen.queryByTestId("status-loading")).toBeNull();

    await act(async () => {
      await vi.runAllTimersAsync();
    });
    await flushAnimationFrames();

    expect(mocks.controls.start).toHaveBeenCalled();

    consoleError.mockRestore();
  });

  it("keeps the streamer name but renders no empty avatar when profileImageUrl is missing", async () => {
    mocks.streamer.mockResolvedValue(
      ok({
        displayName: "Rxdcodx",
        profileImageUrl: undefined,
        chatColor: "#9146FF",
      })
    );

    await startCredits();
    await flushMicrotasks();

    expect(screen.queryByTestId("img-streamer-avatar")).toBeNull();
    expect(screen.getByTestId("text-streamer-name").textContent).toBe(
      "RXDCODX"
    );

    await act(async () => {
      await vi.runAllTimersAsync();
    });
    await flushAnimationFrames();

    expect(mocks.controls.start).toHaveBeenCalled();
  });

  it("renders empty placeholders for all sections when there are no viewers", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));

    await startCredits();
    await flushMicrotasks();

    expect(screen.getByTestId("credits-moderators").textContent).toContain("—");
    expect(screen.getByTestId("credits-vips").textContent).toContain("—");
    expect(screen.getByTestId("credits-followers").textContent).toContain("—");
    expect(screen.getByText("СПАСИБО МОДЕРАТОРАМ")).toBeTruthy();
    expect(screen.getByText("СПАСИБО VIP")).toBeTruthy();
    expect(screen.getByText("СПАСИБО ФОЛОВЕРАМ")).toBeTruthy();
  });

  it("splits viewers into moderators, VIPs and followers and sorts names", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(
      ok([
        {
          userId: "u-f2",
          twitchUser: {
            displayName: "Яна",
            chatColor: "#ff0000",
            profileImageUrl: "https://example.test/yana.png",
          },
        },
        {
          userId: "u-mod",
          twitchUser: {
            displayName: "Модератор",
            isModerator: true,
            chatColor: "#00ff00",
            profileImageUrl: "https://example.test/mod.png",
          },
        },
        {
          userId: "u-f1",
          twitchUser: { displayName: "Анна" },
        },
        {
          userId: "u-vip",
          twitchUser: { displayName: "Вип", isVip: true, isModerator: false },
        },
        { userId: "u-naked" },
      ])
    );

    await startCredits();
    await flushMicrotasks();

    const moderators = screen.getByTestId("credits-moderators");
    expect(moderators.textContent).toContain("Модератор");
    expect(moderators.textContent).not.toContain("Яна");

    expect(screen.getByTestId("credits-vips").textContent).toContain("Вип");

    const followers = screen.getByTestId("credits-followers");
    expect(followers.textContent).toContain("Анна");
    expect(followers.textContent).toContain("Яна");
    // Fallback to userId when there is no Twitch user at all.
    expect(followers.textContent).toContain("u-naked");
    // Sorted by display name (Анна before Яна).
    expect(followers.textContent!.indexOf("Анна")).toBeLessThan(
      followers.textContent!.indexOf("Яна")
    );
    // Profile images render for followers that have them.
    const sources = [...followers.querySelectorAll("img")].map(img =>
      img.getAttribute("src")
    );
    expect(sources).toContain("https://example.test/yana.png");
  });

  it("shows the loading state while viewers are being fetched", async () => {
    const pendingViewers = deferred<ReturnType<typeof ok>>();
    mocks.viewers.mockReturnValue(pendingViewers.promise);
    mocks.streamer.mockResolvedValue(ok(streamerFixture));

    await startCredits();

    expect(screen.getByTestId("status-loading")).toBeTruthy();
    expect(screen.queryByTestId("credits-followers")).toBeNull();

    pendingViewers.resolve(ok([]));
    await flushMicrotasks();

    expect(screen.queryByTestId("status-loading")).toBeNull();
    expect(screen.getByTestId("credits-followers")).toBeTruthy();
  });

  it("falls back to the default streamer title when the streamer payload is unsuccessful", async () => {
    mocks.streamer.mockResolvedValue({
      data: { success: false, result: null, data: null },
    });
    mocks.viewers.mockResolvedValue(ok([]));

    await startCredits();
    await flushMicrotasks();

    expect(screen.queryByTestId("credits-streamer-section")).toBeNull();
    expect(screen.getByText("TWITCH.TV/RXDCODX")).toBeTruthy();
  });

  it("renders nothing scrollable when loading the viewer list fails", async () => {
    const consoleError = vi
      .spyOn(console, "error")
      .mockImplementation(() => {});
    mocks.viewers.mockRejectedValue(new Error("viewers down"));
    mocks.streamer.mockResolvedValue(ok(streamerFixture));

    await startCredits();
    await flushMicrotasks();

    expect(screen.queryByTestId("credits-moderators")).toBeNull();
    expect(screen.queryByTestId("credits-followers")).toBeNull();

    consoleError.mockRestore();
  });

  it("unmutes sessions on unmount cleanup", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));

    const adapter = new FakeHubAdapter();
    adapter.connect(buildOverlayBusHandlers());
    setOverlayAdapter(adapter);

    const { unmount } = render(createElement(Credits));
    for (
      let index = 0;
      index < 10 && adapter.subscriberCount("Credits") === 0;
      index += 1
    ) {
      await flushMicrotasks();
    }
    await act(async () => {
      adapter.emit("Credits");
    });
    await flushMicrotasks();

    mocks.invoke.mockClear();
    unmount();

    expect(mocks.invoke).toHaveBeenCalledWith("UnmuteSessions");
    setOverlayAdapter(null);
  });
});
