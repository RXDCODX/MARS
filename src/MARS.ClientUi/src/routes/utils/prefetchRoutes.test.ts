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
});
