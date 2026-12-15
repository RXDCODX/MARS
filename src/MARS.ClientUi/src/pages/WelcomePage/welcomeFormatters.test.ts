import { afterEach, describe, expect, it, vi } from "vitest";

import { loadServerStats } from "./welcomeApi";
import {
  formatBytes,
  formatRelativeTime,
  formatUptime,
  progressStrokeColor,
} from "./welcomeFormatters";

describe("welcomeFormatters", () => {
  it("formatBytes по диапазонам", () => {
    expect(formatBytes()).toBe("0 B");
    expect(formatBytes(0)).toBe("0 B");
    expect(formatBytes(-5)).toBe("0 B");
    expect(formatBytes(512)).toBe("512 B");
    expect(formatBytes(2048)).toBe("2 KB");
    expect(formatBytes(5 * 1024 * 1024)).toBe("5 MB");
  });

  it("formatUptime собирает дни/часы/минуты/секунды", () => {
    expect(formatUptime()).toBe("0с");
    expect(formatUptime(5)).toBe("5с");
    expect(formatUptime(65)).toBe("1м 5с");
    expect(formatUptime(3665)).toBe("1ч 1м 5с");
    expect(formatUptime(90061)).toBe("1д 1ч 1м 1с");
  });

  it("formatRelativeTime по давности", () => {
    expect(formatRelativeTime()).toBe("нет данных");
    const now = Date.now();
    expect(formatRelativeTime(new Date(now).toISOString())).toBe("0с назад");
    expect(formatRelativeTime(new Date(now - 5 * 60_000).toISOString())).toBe(
      "5м назад"
    );
    expect(formatRelativeTime(new Date(now - 3 * 3600_000).toISOString())).toBe(
      "3ч назад"
    );
    expect(
      formatRelativeTime(new Date(now - 2 * 86400_000).toISOString())
    ).toBe("2д назад");
  });

  it("progressStrokeColor по порогам", () => {
    expect(progressStrokeColor(90)).toContain("danger");
    expect(progressStrokeColor(70)).toContain("warning");
    expect(progressStrokeColor(10)).toContain("success");
  });
});

describe("loadServerStats", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("успех возвращает result", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        json: async () => ({ success: true, result: { ok: 1 } }),
      })
    );
    await expect(loadServerStats()).resolves.toEqual({ ok: 1 });
  });

  it("конверт с ошибкой бросает errorMessage, без него — общее сообщение", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        json: async () => ({ success: false, errorMessage: "bad stats" }),
      })
    );
    await expect(loadServerStats()).rejects.toThrow("bad stats");

    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        json: async () => ({ success: false }),
      })
    );
    await expect(loadServerStats()).rejects.toThrow("Ошибка получения данных");
  });

  it("сетевая ошибка сводится к «Сервер недоступен», abort пробрасывается", async () => {
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new Error("down")));
    await expect(loadServerStats()).rejects.toThrow("Сервер недоступен");

    const controller = new AbortController();
    controller.abort();
    await expect(loadServerStats(controller.signal)).rejects.toThrow("down");
  });

  it("ошибка парсинга json сводится к «Сервер недоступен»", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        json: async () => {
          throw new Error("bad json");
        },
      })
    );
    await expect(loadServerStats()).rejects.toThrow("Сервер недоступен");
  });
});
