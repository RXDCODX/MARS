import { createElement, forwardRef } from "react";
import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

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
  throwBackgroundError: false,
  backgroundRenderAttempts: 0,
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

vi.mock("@/components/ReactBitsBackgrounds/registry", () => ({
  allReactBitsBackgroundNames: ["Aurora", "LightPillar"],
  reactBitsBackgroundComponentRegistry: {
    Aurora: () => createElement("div", { "data-testid": "background-aurora" }),
    LightPillar: () => {
      mocks.backgroundRenderAttempts += 1;
      if (mocks.throwBackgroundError) {
        throw new Error("background render failed");
      }
      return createElement("div", { "data-testid": "background-lightpillar" });
    },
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

async function startCredits(backgroundName?: string) {
  const adapter = new FakeHubAdapter();
  adapter.connect(buildOverlayBusHandlers());
  setOverlayAdapter(adapter);

  render(createElement(Credits, backgroundName ? { backgroundName } : {}));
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
    mocks.throwBackgroundError = false;
    mocks.backgroundRenderAttempts = 0;
    frames = [];

    mocks.viewers.mockResolvedValue(ok([]));
    mocks.invoke.mockReset();
    mocks.invoke.mockResolvedValue(undefined);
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

  it("mutes sessions even when the music track cannot be selected", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    const getItem = vi
      .spyOn(Storage.prototype, "getItem")
      .mockImplementation(() => {
        throw new Error("storage unavailable");
      });

    await startCredits();
    await flushMicrotasks();

    expect(mocks.invoke).toHaveBeenCalledWith("MuteAll");
    getItem.mockRestore();
  });

  it("logs MuteAll rejection instead of swallowing it", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    const consoleError = vi
      .spyOn(console, "error")
      .mockImplementation(() => {});
    mocks.invoke.mockImplementation((method: string) =>
      method === "MuteAll"
        ? Promise.reject(new Error("hub rejected"))
        : Promise.resolve(undefined)
    );

    await startCredits();
    await flushMicrotasks();

    expect(consoleError).toHaveBeenCalledWith(
      "Ошибка вызова MuteAll:",
      expect.any(Error)
    );
    consoleError.mockRestore();
  });

  // The first dynamic import of a mocked mp3 needs real event-loop turns;
  // under fake timers alone the music chain may not have run yet.
  async function settleMusicChain() {
    vi.useRealTimers();
    for (let index = 0; index < 3; index += 1) {
      await act(async () => {
        await new Promise(resolve => setTimeout(resolve, 20));
      });
    }
    vi.useFakeTimers();
  }

  it("retries the music track unmuted after autoplay rejection", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));
    const play = HTMLMediaElement.prototype.play as unknown as {
      mockRejectedValueOnce: (error: Error) => void;
    };

    // First emit warms the music import under real timers (switching timer
    // implementations discards the first animation timeout); the second
    // emit then runs fully under fake timers with the loader cached.
    const adapter = await startCredits();
    await settleMusicChain();
    play.mockRejectedValueOnce(new Error("autoplay blocked"));
    await act(async () => {
      adapter.emit("Credits");
    });
    // The second track's module may also be cold; poll under real timers
    // until the rejected play() lands in the catch (muted=true), then the
    // 200ms retry timer clears it.
    vi.useRealTimers();
    const audio = document.querySelector("audio");
    await waitFor(
      () => {
        expect(audio?.muted).toBe(true);
      },
      { timeout: 5000 }
    );
    expect(mocks.invoke).toHaveBeenCalledWith("MuteAll");
    await waitFor(
      () => {
        expect(audio?.muted).toBe(false);
      },
      { timeout: 5000 }
    );
  });

  it("waits for images to load or fail before starting the scroll", async () => {
    Object.defineProperty(HTMLImageElement.prototype, "complete", {
      configurable: true,
      get: () => false,
    });
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(
      ok([
        {
          userId: "u-anna",
          twitchUser: {
            displayName: "Анна",
            profileImageUrl: "https://example.test/anna.png",
          },
        },
      ])
    );

    await startCredits();
    await flushMicrotasks();
    const startCallsBefore = mocks.controls.start.mock.calls.length;

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    // Fake rAF frames scheduled by the animation start sit past the 2s edge.
    await act(async () => {
      await vi.advanceTimersByTimeAsync(100);
    });
    await flushMicrotasks();
    await flushMicrotasks();
    expect(mocks.controls.start.mock.calls.length).toBe(startCallsBefore);

    const images = [...document.querySelectorAll("img")];
    expect(images.length).toBeGreaterThan(0);
    // Первая картинка «ошибается», остальные загружаются — обе ветки
    // waitImagesLoaded должны отпустить анимацию.
    fireEvent.error(images[0]!);
    for (const image of images.slice(1)) {
      fireEvent.load(image);
    }
    await flushMicrotasks();
    await flushMicrotasks();
    await flushMicrotasks();

    expect(mocks.controls.start.mock.calls.length).toBeGreaterThan(
      startCallsBefore
    );
  });

  it("abandons the first run when a new Credits event lands while images load", async () => {
    Object.defineProperty(HTMLImageElement.prototype, "complete", {
      configurable: true,
      get: () => false,
    });
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));

    const adapter = await startCredits();
    await flushMicrotasks();
    const startCallsBefore = mocks.controls.start.mock.calls.length;

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(100);
    });
    await flushMicrotasks();
    await flushMicrotasks();

    // Animation run is parked in waitImagesLoaded; a new event bumps runId.
    await act(async () => {
      adapter.emit("Credits");
    });
    await flushMicrotasks();
    await flushMicrotasks();

    for (const image of [...document.querySelectorAll("img")]) {
      fireEvent.load(image);
    }
    await flushMicrotasks();
    await flushMicrotasks();

    // Stale run returned instead of calling controls.start; the new run's
    // 2s animation timeout has not been advanced yet.
    expect(mocks.controls.start.mock.calls.length).toBe(startCallsBefore);
  });

  it("skips a second credits load while one is already in flight", async () => {
    const pendingViewers = deferred<ReturnType<typeof ok>>();
    mocks.viewers.mockReturnValue(pendingViewers.promise);
    mocks.streamer.mockResolvedValue(ok(streamerFixture));

    const adapter = await startCredits();
    await flushMicrotasks();
    const callsAfterFirst = mocks.viewers.mock.calls.length;

    await act(async () => {
      adapter.emit("Credits");
    });
    await flushMicrotasks();

    expect(mocks.viewers.mock.calls.length).toBe(callsAfterFirst);

    pendingViewers.resolve(ok([]));
    await flushMicrotasks();
  });

  it("fires the music fade-out timer while the scroll is still running", async () => {
    const pendingStart = deferred<unknown>();
    mocks.controls.start.mockReturnValue(pendingStart.promise);
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));

    const adapter = await startCredits();
    await settleMusicChain();
    await act(async () => {
      adapter.emit("Credits");
    });
    // Под нагрузкой полного прогона цепочка import/fetch длиннее:
    // даём ей устояться рядом флюшей, иначе 2с-таймаут анимации сработает
    // раньше готовности контента и controls.start не вызовется.
    for (let index = 0; index < 8; index += 1) {
      await flushMicrotasks();
    }
    // Music graph exists (MuteAll before play), so the fade timer will be
    // scheduled once the animation reaches controls.start.
    expect(mocks.invoke).toHaveBeenCalledWith("MuteAll");

    // runAllTimersAsync interleaves microtasks: animation timeout fires,
    // controls.start stays pending, and the 40s fade timer fires behind it.
    await act(async () => {
      await vi.runAllTimersAsync();
    });
    for (let index = 0; index < 4; index += 1) {
      await flushMicrotasks();
    }
    expect(mocks.controls.start).toHaveBeenCalled();

    pendingStart.resolve(undefined);
    await flushMicrotasks();
    await flushMicrotasks();
    expect(mocks.invoke).toHaveBeenCalledWith("UnmuteSessions");
  });

  it("clears the pending fade timer on unmount", async () => {
    const pendingStart = deferred<unknown>();
    mocks.controls.start.mockReturnValue(pendingStart.promise);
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
    await settleMusicChain();
    await act(async () => {
      adapter.emit("Credits");
    });
    await flushMicrotasks();
    await flushMicrotasks();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(100);
    });
    await flushMicrotasks();
    expect(mocks.controls.start).toHaveBeenCalled();

    unmount();
    await act(async () => {
      vi.advanceTimersByTime(40_000);
    });
    pendingStart.resolve(undefined);
    await flushMicrotasks();
    setOverlayAdapter(null);
  });

  it("abandons a stale animation run when a new Credits event arrives mid-setup", async () => {
    const pendingSet = deferred<unknown>();
    mocks.controls.set.mockReturnValueOnce(pendingSet.promise);
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));

    const adapter = await startCredits();
    await flushMicrotasks();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(100);
    });
    await flushMicrotasks();
    await flushMicrotasks();

    await act(async () => {
      adapter.emit("Credits");
    });
    await flushMicrotasks();
    await flushMicrotasks();

    pendingSet.resolve(undefined);
    await flushMicrotasks();
    await flushMicrotasks();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(100);
    });
    await flushMicrotasks();
    await flushMicrotasks();
    await flushMicrotasks();

    // The first run reached controls.set (pending), then a new Credits event
    // bumped the run id: the stale run must abandon instead of starting,
    // and the captured second run still sees isAnimating=true and returns.
    expect(mocks.controls.set.mock.calls.length).toBeGreaterThanOrEqual(1);
    expect(mocks.controls.start).not.toHaveBeenCalled();
  });

  it("renders the background requested by backgroundName", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));

    await startCredits("Aurora");
    await flushMicrotasks();

    expect(screen.getByTestId("background-aurora")).toBeTruthy();
    expect(screen.queryByTestId("background-lightpillar")).toBeNull();
  });

  it("falls back to a random background when backgroundName is unknown", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));
    vi.spyOn(Math, "random").mockReturnValue(0);

    await startCredits("NoSuchBackground");
    await flushMicrotasks();

    expect(screen.getByTestId("background-aurora")).toBeTruthy();
    expect(screen.queryByTestId("background-lightpillar")).toBeNull();
  });

  it("keeps the credits content when the selected background throws", async () => {
    const consoleError = vi
      .spyOn(console, "error")
      .mockImplementation(() => {});
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));
    mocks.throwBackgroundError = true;

    await startCredits("LightPillar");
    await flushMicrotasks();

    expect(screen.queryByTestId("background-lightpillar")).toBeNull();
    expect(screen.queryByTestId("error-boundary")).toBeNull();
    expect(screen.getByTestId("credits-followers")).toBeTruthy();
    expect(screen.getByText("СПАСИБО ФОЛОВЕРАМ")).toBeTruthy();

    consoleError.mockRestore();
  });

  it("retries a throwing background on a repeated Credits event with the same backgroundName", async () => {
    const consoleError = vi
      .spyOn(console, "error")
      .mockImplementation(() => {});
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));
    mocks.throwBackgroundError = true;

    const adapter = new FakeHubAdapter();
    adapter.connect(buildOverlayBusHandlers());
    setOverlayAdapter(adapter);
    render(createElement(Credits, { backgroundName: "LightPillar" }));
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
    const attemptsAfterFirstEvent = mocks.backgroundRenderAttempts;
    expect(attemptsAfterFirstEvent).toBeGreaterThan(0);
    expect(screen.queryByTestId("background-lightpillar")).toBeNull();
    expect(screen.getByTestId("credits-followers")).toBeTruthy();

    await act(async () => {
      adapter.emit("Credits");
    });
    await flushMicrotasks();

    expect(mocks.backgroundRenderAttempts).toBeGreaterThan(
      attemptsAfterFirstEvent
    );
    expect(screen.getByTestId("credits-followers")).toBeTruthy();

    consoleError.mockRestore();
  });

  it("uses the latest backgroundName on a repeated Credits event", async () => {
    mocks.streamer.mockResolvedValue(ok(streamerFixture));
    mocks.viewers.mockResolvedValue(ok([]));

    const adapter = new FakeHubAdapter();
    adapter.connect(buildOverlayBusHandlers());
    setOverlayAdapter(adapter);
    const { rerender } = render(
      createElement(Credits, { backgroundName: "Aurora" })
    );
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
    expect(screen.getByTestId("background-aurora")).toBeTruthy();

    rerender(createElement(Credits, { backgroundName: "LightPillar" }));
    await flushMicrotasks();
    await act(async () => {
      adapter.emit("Credits");
    });
    await flushMicrotasks();

    expect(screen.queryByTestId("background-aurora")).toBeNull();
    expect(screen.getByTestId("background-lightpillar")).toBeTruthy();
  });

  it("hides the announce after its fade-out completes", async () => {
    const adapter = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(adapter);

    render(createElement(Credits));
    for (
      let index = 0;
      index < 10 && adapter.subscriberCount("Credits") === 0;
      index += 1
    ) {
      await flushMicrotasks();
    }
    await flushMicrotasks();
    await flushMicrotasks();

    expect(screen.queryByText("Credits")).toBeTruthy();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(5000);
    });
    await flushMicrotasks();

    expect(screen.queryByText("Credits")).toBeNull();
    await useOverlayHubStore.getState().reset();
  });
});
