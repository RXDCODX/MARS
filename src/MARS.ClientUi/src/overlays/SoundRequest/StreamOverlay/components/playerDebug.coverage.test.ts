import { afterEach, describe, expect, it, vi } from "vitest";

import {
  describePlayerError,
  playerDebugEnabled,
  SR_PLAYER_DEBUG_PREFIX,
  StreamPlayerDiagnostics,
} from "./playerDebug";

type DiagnosticsInternals = {
  sample: () => void;
  emitSummary: (now: number) => void;
};

const createVideoFrameMetadata = (
  overrides: Partial<VideoFrameCallbackMetadata> = {}
): VideoFrameCallbackMetadata => ({
  expectedDisplayTime: 0,
  height: 0,
  mediaTime: 0,
  presentedFrames: 0,
  presentationTime: 0,
  width: 0,
  ...overrides,
});

describe("playerDebug coverage", () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    vi.unstubAllEnvs();
    vi.restoreAllMocks();
    localStorage.clear();
    history.replaceState({}, "", location.pathname);
  });

  it("разбирает ошибки и учитывает runtime-переопределения", () => {
    expect(
      describePlayerError({
        name: "AbortError",
        message: "boom",
        code: "E_ABORT",
      })
    ).toEqual({ name: "AbortError", message: "boom", code: "E_ABORT" });
    expect(
      describePlayerError({ name: 1, message: undefined, code: {} })
    ).toEqual({
      name: undefined,
      message: undefined,
      code: undefined,
    });
    expect(describePlayerError("plain")).toEqual({ message: "plain" });

    vi.stubEnv("VITE_SR_PLAYER_DEBUG", "true");
    expect(playerDebugEnabled()).toBe(true);

    vi.stubEnv("VITE_SR_PLAYER_DEBUG", "false");
    expect(playerDebugEnabled()).toBe(false);

    vi.stubEnv("VITE_SR_PLAYER_DEBUG", "");
    vi.stubEnv("MODE", "production");
    vi.stubEnv("DEV", false);
    vi.stubGlobal("location", {
      ...location,
      hostname: "localhost",
      search: "",
    });
    expect(playerDebugEnabled()).toBe(true);

    vi.stubGlobal("location", {
      ...location,
      hostname: "example.com",
      search: "",
    });
    vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
      throw new Error("storage disabled");
    });
    expect(playerDebugEnabled()).toBe(false);
  });

  it("переживает недоступные media API и нечисловые значения", () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    const video = document.createElement("video");
    Object.defineProperties(video, {
      currentTime: {
        configurable: true,
        get: () => NaN,
      },
      buffered: {
        configurable: true,
        value: {
          length: 2,
          start: (index: number) => (index === 0 ? 0 : 4),
          end: (index: number) => (index === 0 ? 4.2 : 11),
        },
      },
    });
    let isQualityThrows = false;
    Object.defineProperty(video, "getVideoPlaybackQuality", {
      configurable: true,
      value: () => {
        if (isQualityThrows) {
          throw new Error("quality unavailable");
        }
        return {
          totalVideoFrames: 10,
          droppedVideoFrames: 1,
          corruptedVideoFrames: 0,
        };
      },
    });

    const diagnostics = new StreamPlayerDiagnostics(video);
    const withQuality = diagnostics.snapshot() as {
      media: { quality: unknown; buffered: number[][]; currentTime: number };
    };
    expect(withQuality.media.quality).toEqual({
      total: 10,
      dropped: 1,
      corrupted: 0,
    });
    expect(withQuality.media.buffered).toEqual([
      [0, 4.2],
      [4, 11],
    ]);
    expect(withQuality.media.currentTime).toBe(0);

    isQualityThrows = true;
    const withoutQuality = diagnostics.snapshot() as {
      media: { quality: unknown };
    };
    expect(withoutQuality.media.quality).toBeNull();

    const circular: Record<string, unknown> = { ok: true };
    circular.self = circular;
    diagnostics.log("circular", circular);
  });

  it("останавливает незапущенную диагностику и публикует API снимка", async () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    vi.spyOn(console, "error").mockImplementation(() => {});
    const video = document.createElement("video");
    const diagnostics = new StreamPlayerDiagnostics(video);
    diagnostics.stop();

    diagnostics.start();
    diagnostics.start();
    const api = (
      globalThis as unknown as {
        __srPlayerDebug?: {
          snapshot: () => Record<string, unknown>;
          copy: () => Promise<boolean>;
          dump: () => void;
          reset: () => void;
        };
      }
    ).__srPlayerDebug;
    expect(api).toBeTruthy();

    for (let index = 0; index < 501; index += 1) {
      diagnostics.log("bulk", { index });
    }
    const snapshot = api?.snapshot() as { entries: unknown[] };
    expect(snapshot.entries).toHaveLength(500);

    api?.dump();
    api?.reset();
    expect(
      (api?.snapshot() as { entries: Array<{ type: string }> }).entries.map(
        entry => entry.type
      )
    ).toContain("debug:reset");

    const writeText = vi.fn().mockRejectedValue(new Error("clipboard denied"));
    const original = Object.getOwnPropertyDescriptor(navigator, "clipboard");
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: { writeText },
    });
    try {
      await expect(api?.copy()).resolves.toBe(false);
    } finally {
      if (original) {
        Object.defineProperty(navigator, "clipboard", original);
      } else {
        Reflect.deleteProperty(navigator, "clipboard");
      }
    }
    expect(warn).toHaveBeenCalledWith(
      expect.stringContaining("debug:copy-failed")
    );

    diagnostics.stop();
  });

  it("логирует события media, документа и окна", () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    const error = vi.spyOn(console, "error").mockImplementation(() => {});
    const video = document.createElement("video");
    const diagnostics = new StreamPlayerDiagnostics(video);
    diagnostics.start();

    for (const type of [
      "loadstart",
      "playing",
      "waiting",
      "stalled",
      "error",
      "seeking",
      "ended",
      "emptied",
      "ratechange",
    ]) {
      video.dispatchEvent(new Event(type));
    }
    video.dispatchEvent(new Event("timeupdate"));
    document.dispatchEvent(new Event("visibilitychange"));
    dispatchEvent(new Event("focus"));
    dispatchEvent(new Event("blur"));
    dispatchEvent(
      new ErrorEvent("error", {
        message: "window failed",
        filename: "player.ts",
        lineno: 1,
        colno: 2,
        error: new Error("window cause"),
      })
    );
    const rejection = new Event("unhandledrejection");
    Object.defineProperty(rejection, "reason", {
      value: new Error("rejected"),
    });
    dispatchEvent(rejection);

    const snapshot = diagnostics.snapshot() as {
      counters: { timeupdateCount: number; entries: number };
      entries: Array<{ type: string; level: string }>;
    };
    expect(snapshot.counters.timeupdateCount).toBe(1);
    expect(snapshot.entries.map(entry => entry.type)).toEqual(
      expect.arrayContaining([
        "media:loadstart",
        "media:waiting",
        "media:stalled",
        "media:error",
        "page:visibility",
        "page:focus",
        "page:blur",
        "window:error",
        "window:unhandled-rejection",
      ])
    );
    expect(warn).toHaveBeenCalledWith(
      expect.stringContaining(`${SR_PLAYER_DEBUG_PREFIX} `)
    );
    expect(error).toHaveBeenCalledWith(expect.stringContaining("window:error"));

    diagnostics.stop();
  });

  it("считает лаги rAF и останавливает цикл после stop", () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    vi.spyOn(console, "warn").mockImplementation(() => {});
    const frames: FrameRequestCallback[] = [];
    let nextId = 0;
    vi.stubGlobal(
      "requestAnimationFrame",
      vi.fn((callback: FrameRequestCallback) => {
        frames.push(callback);
        nextId += 1;
        return nextId;
      })
    );
    vi.stubGlobal("cancelAnimationFrame", vi.fn());
    const diagnostics = new StreamPlayerDiagnostics(
      document.createElement("video")
    );
    diagnostics.start();

    frames.shift()?.(1000);
    frames.shift()?.(1070);
    frames.shift()?.(1230);
    frames.shift()?.(1800);

    const originalVisibility = Object.getOwnPropertyDescriptor(
      document,
      "visibilityState"
    );
    Object.defineProperty(document, "visibilityState", {
      configurable: true,
      get: () => "hidden",
    });
    try {
      frames.shift()?.(1900);
    } finally {
      if (originalVisibility) {
        Object.defineProperty(document, "visibilityState", originalVisibility);
      } else {
        Reflect.deleteProperty(document, "visibilityState");
      }
    }

    diagnostics.stop();
    const staleFrame = frames.shift();
    staleFrame?.(2000);
    expect(
      (diagnostics.snapshot() as { entries: Array<{ type: string }> }).entries
    ).toEqual(
      expect.arrayContaining([expect.objectContaining({ type: "lag:raf-gap" })])
    );
  });

  it("измеряет video frame callbacks и long tasks", () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    const video = document.createElement("video");
    const vfcCallbacks: VideoFrameRequestCallback[] = [];
    const cancelVideoFrameCallback = vi.fn();
    const requestVideoFrameCallback = vi.fn(
      (callback: VideoFrameRequestCallback) => {
        vfcCallbacks.push(callback);
        return vfcCallbacks.length;
      }
    );
    Object.defineProperties(video, {
      requestVideoFrameCallback: {
        configurable: true,
        value: requestVideoFrameCallback,
      },
      cancelVideoFrameCallback: {
        configurable: true,
        value: cancelVideoFrameCallback,
      },
    });

    const observerState: { callback?: PerformanceObserverCallback } = {};
    class FakePerformanceObserver {
      observe = vi.fn();
      disconnect = vi.fn();
      constructor(callback: PerformanceObserverCallback) {
        observerState.callback = callback;
      }
    }
    vi.stubGlobal("PerformanceObserver", FakePerformanceObserver);

    const diagnostics = new StreamPlayerDiagnostics(video);
    diagnostics.start();

    vfcCallbacks.shift()?.(
      1000,
      createVideoFrameMetadata({
        mediaTime: 1,
        presentedFrames: 1,
        processingDuration: 0.01,
      })
    );
    vfcCallbacks.shift()?.(
      1200,
      createVideoFrameMetadata({
        mediaTime: 2,
        presentedFrames: 2,
        processingDuration: 0.02,
      })
    );
    vfcCallbacks.shift()?.(
      1210,
      createVideoFrameMetadata({ mediaTime: 3, presentedFrames: 3 })
    );

    const entries = {
      getEntries: () => [{ duration: 180, startTime: 20, name: "self" }],
    };
    observerState.callback?.(
      entries as unknown as PerformanceObserverEntryList,
      {
        disconnect: vi.fn(),
        observe: vi.fn(),
        takeRecords: () => [],
      } as unknown as PerformanceObserver
    );

    const originalVisibility = Object.getOwnPropertyDescriptor(
      document,
      "visibilityState"
    );
    Object.defineProperty(document, "visibilityState", {
      configurable: true,
      get: () => "hidden",
    });
    try {
      observerState.callback?.(
        entries as unknown as PerformanceObserverEntryList,
        {} as PerformanceObserver
      );
    } finally {
      if (originalVisibility) {
        Object.defineProperty(document, "visibilityState", originalVisibility);
      } else {
        Reflect.deleteProperty(document, "visibilityState");
      }
    }

    diagnostics.stop();
    expect(cancelVideoFrameCallback).toHaveBeenCalled();
    const stale = vfcCallbacks[0];
    stale?.(
      1300,
      createVideoFrameMetadata({ mediaTime: 4, presentedFrames: 4 })
    );
    expect(warn).toHaveBeenCalledWith(
      expect.stringContaining("lag:video-frame-gap")
    );
    expect(warn).toHaveBeenCalledWith(expect.stringContaining("lag:long-task"));

    vi.stubGlobal("PerformanceObserver", undefined);
    const noObserver = new StreamPlayerDiagnostics(
      document.createElement("video")
    );
    noObserver.start();
    noObserver.stop();
  });

  it("собирает сэмплы, дрейф, dropped frames и summary", () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    vi.stubGlobal(
      "requestAnimationFrame",
      vi.fn(() => 1)
    );
    vi.stubGlobal("cancelAnimationFrame", vi.fn());

    const video = document.createElement("video");
    let isPaused = true;
    let isEnded = false;
    let currentTime = 0;
    let quality = {
      totalVideoFrames: 100,
      droppedVideoFrames: 0,
      corruptedVideoFrames: 0,
    };
    Object.defineProperties(video, {
      paused: {
        configurable: true,
        get: () => isPaused,
      },
      ended: {
        configurable: true,
        get: () => isEnded,
      },
      currentTime: {
        configurable: true,
        get: () => currentTime,
        set: value => {
          currentTime = value;
        },
      },
      getVideoPlaybackQuality: {
        configurable: true,
        value: () => quality,
      },
    });

    let now = 1000;
    vi.spyOn(performance, "now").mockImplementation(() => now);
    const mediaEntry = {
      name: "https://example.test/api/SoundRequest/cache/video.mp4",
      duration: 12.34,
      transferSize: 100,
      decodedBodySize: 90,
      initiatorType: "video",
    } as PerformanceResourceTiming;
    let resourceEntries: PerformanceResourceTiming[] = [mediaEntry];
    vi.spyOn(performance, "getEntriesByType").mockImplementation(type =>
      type === "resource" ? resourceEntries : []
    );
    const memoryDescriptor = Object.getOwnPropertyDescriptor(
      performance,
      "memory"
    );
    Object.defineProperty(performance, "memory", {
      configurable: true,
      value: {
        usedJSHeapSize: 10 * 1024 * 1024,
        totalJSHeapSize: 20 * 1024 * 1024,
        jsHeapSizeLimit: 100 * 1024 * 1024,
      },
    });

    try {
      const diagnostics = new StreamPlayerDiagnostics(video);
      const internals = diagnostics as unknown as DiagnosticsInternals;
      internals.sample();

      diagnostics.start();
      isPaused = true;
      now = 1500;
      internals.sample();

      isPaused = false;
      isEnded = false;
      currentTime = 5;
      quality = {
        totalVideoFrames: 110,
        droppedVideoFrames: 3,
        corruptedVideoFrames: 2,
      };
      now = 4000;
      internals.sample();

      quality = {
        totalVideoFrames: 120,
        droppedVideoFrames: 3,
        corruptedVideoFrames: 2,
      };
      currentTime = 5.5;
      now = 7000;
      internals.sample();

      resourceEntries = [
        {
          ...mediaEntry,
          name: "/not-an-absolute-url",
        },
      ];
      internals.emitSummary(12_000);
      diagnostics.stop();

      expect(warn).toHaveBeenCalledWith(
        expect.stringContaining("lag:sampling-gap")
      );
      expect(warn).toHaveBeenCalledWith(
        expect.stringContaining("lag:clock-drift")
      );
      expect(warn).toHaveBeenCalledWith(
        expect.stringContaining("lag:dropped-frames")
      );
      const snapshot = diagnostics.snapshot() as {
        entries: Array<{ type: string }>;
      };
      expect(snapshot.entries).toEqual(
        expect.arrayContaining([
          expect.objectContaining({ type: "sample:summary" }),
        ])
      );
    } finally {
      if (memoryDescriptor) {
        Object.defineProperty(performance, "memory", memoryDescriptor);
      } else {
        Reflect.deleteProperty(performance, "memory");
      }
    }
  });

  it("запускает периодический сэмпл по таймеру", () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    vi.stubGlobal(
      "requestAnimationFrame",
      vi.fn(() => 1)
    );
    vi.stubGlobal("cancelAnimationFrame", vi.fn());
    vi.useFakeTimers();
    const diagnostics = new StreamPlayerDiagnostics(
      document.createElement("video")
    );
    diagnostics.start();
    vi.advanceTimersByTime(1100);
    diagnostics.stop();
  });
});
