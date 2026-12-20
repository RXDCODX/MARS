import { afterEach, describe, expect, it, vi } from "vitest";

import {
  SR_PLAYER_DEBUG_PREFIX,
  StreamPlayerDiagnostics,
  playerDebugEnabled,
} from "./playerDebug";

describe("playerDebug", () => {
  afterEach(() => {
    localStorage.clear();
    window.history.replaceState({}, "", `${window.location.pathname}`);
    vi.restoreAllMocks();
  });

  it("по умолчанию выключен в тестовом окружении", () => {
    expect(playerDebugEnabled()).toBe(false);
  });

  it("включается query-параметром playerDebug", () => {
    window.history.replaceState({}, "", "?playerDebug=1");
    expect(playerDebugEnabled()).toBe(true);

    window.history.replaceState({}, "", "?playerDebug=0");
    expect(playerDebugEnabled()).toBe(false);
  });

  it("включается и выключается через localStorage", () => {
    localStorage.setItem("mars:sr-player-debug", "1");
    expect(playerDebugEnabled()).toBe(true);

    localStorage.setItem("mars:sr-player-debug", "false");
    expect(playerDebugEnabled()).toBe(false);
  });

  it("пишет структурированные записи и отдаёт снимок", () => {
    const info = vi.spyOn(console, "info").mockImplementation(() => {});
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    const error = vi.spyOn(console, "error").mockImplementation(() => {});
    const video = document.createElement("video");
    const diagnostics = new StreamPlayerDiagnostics(video);

    diagnostics.log("test:info", { value: 1 });
    diagnostics.warn("test:warn", { value: 2 });
    diagnostics.error("test:error", { value: 3 });

    const snapshot = diagnostics.snapshot() as {
      entries: Array<{
        type: string;
        level: string;
        data?: Record<string, unknown>;
      }>;
      media: { paused: boolean; currentTime: number };
    };

    expect(snapshot.entries.map(entry => entry.type)).toEqual([
      "test:info",
      "test:warn",
      "test:error",
    ]);
    expect(snapshot.entries.map(entry => entry.level)).toEqual([
      "info",
      "warn",
      "error",
    ]);
    expect(snapshot.entries[0]?.data).toEqual({ value: 1 });
    expect(snapshot.media.paused).toBe(true);
    expect(snapshot.media.currentTime).toBe(0);

    expect(info).toHaveBeenCalledWith(
      expect.stringContaining(`${SR_PLAYER_DEBUG_PREFIX} `)
    );
    expect(warn).toHaveBeenCalledWith(
      expect.stringContaining(`${SR_PLAYER_DEBUG_PREFIX} `)
    );
    expect(error).toHaveBeenCalledWith(
      expect.stringContaining(`${SR_PLAYER_DEBUG_PREFIX} `)
    );
  });

  it("стартует и останавливает сбор, публикуя и убирая window.__srPlayerDebug", () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    vi.spyOn(console, "warn").mockImplementation(() => {});
    vi.spyOn(console, "error").mockImplementation(() => {});
    const video = document.createElement("video");
    const diagnostics = new StreamPlayerDiagnostics(video);

    diagnostics.start();
    const api = (window as Window & { __srPlayerDebug?: unknown })
      .__srPlayerDebug;
    expect(api).toBeTruthy();

    diagnostics.stop();
    expect(
      (window as Window & { __srPlayerDebug?: unknown }).__srPlayerDebug
    ).toBeUndefined();
  });

  it("copy() копирует JSON снимка в буфер обмена", async () => {
    vi.spyOn(console, "info").mockImplementation(() => {});
    const writeText = vi.fn(async () => {});
    const original = Object.getOwnPropertyDescriptor(navigator, "clipboard");
    Object.defineProperty(navigator, "clipboard", {
      configurable: true,
      value: { writeText },
    });
    try {
      const diagnostics = new StreamPlayerDiagnostics(
        document.createElement("video")
      );
      diagnostics.log("test:copy", { ok: true });

      await expect(diagnostics.copy()).resolves.toBe(true);
      expect(writeText).toHaveBeenCalledWith(
        expect.stringContaining('"type": "test:copy"')
      );
    } finally {
      if (original) {
        Object.defineProperty(navigator, "clipboard", original);
      } else {
        Reflect.deleteProperty(navigator, "clipboard");
      }
    }
  });
});
