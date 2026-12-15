import { beforeEach, describe, expect, it, vi } from "vitest";

import {
  criticalComponents,
  prefetchComponents,
  prefetchNonCriticalComponents,
  registerCriticalComponents,
  registerPrefetchComponents,
} from "./prefetchRoutes";

describe("prefetchRoutes", () => {
  beforeEach(() => {
    prefetchComponents.length = 0;
    criticalComponents.length = 0;
  });

  it("регистрирует компоненты", () => {
    const loader = vi.fn(() => Promise.resolve({ default: {} }));
    registerPrefetchComponents([loader as never]);
    registerCriticalComponents([loader as never]);
    expect(prefetchComponents).toHaveLength(1);
    expect(criticalComponents).toHaveLength(1);
  });

  it("возвращает пустой результат при отсутствии компонентов", async () => {
    const result = await prefetchNonCriticalComponents();
    expect(result).toEqual({ loaded: 0, total: 0, errors: [] });
  });

  it("загружает компоненты через fallback setTimeout, ошибку собирает в errors", async () => {
    vi.useFakeTimers();
    try {
      const ok = vi.fn().mockResolvedValue({ default: {} });
      const bad = vi.fn().mockRejectedValue(new Error("chunk fail"));
      registerPrefetchComponents([ok as never, bad as never]);
      const warn = vi.spyOn(console, "warn").mockImplementation(() => {});

      const pending = prefetchNonCriticalComponents();
      await vi.advanceTimersByTimeAsync(100);
      await vi.advanceTimersByTimeAsync(100);
      await vi.advanceTimersByTimeAsync(100);

      const result = await pending;
      expect(result.loaded).toBe(1);
      expect(result.total).toBe(2);
      expect(result.errors).toHaveLength(1);
      expect(warn).toHaveBeenCalled();
      warn.mockRestore();
    } finally {
      vi.useRealTimers();
    }
  });

  it("загружает компоненты через requestIdleCallback, когда он доступен", async () => {
    const ok = vi.fn().mockResolvedValue({ default: {} });
    registerPrefetchComponents([ok as never]);
    vi.stubGlobal("requestIdleCallback", (cb: () => void) => {
      cb();
      return 1;
    });
    try {
      const result = await prefetchNonCriticalComponents();
      expect(result).toEqual({ loaded: 1, total: 1, errors: [] });
    } finally {
      vi.unstubAllGlobals();
    }
  });
});
