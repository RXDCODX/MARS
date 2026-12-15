import { act, renderHook } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import {
  useIsDesktop,
  useIsMobile,
  useIsTablet,
  useMediaQuery,
} from "./useMediaQuery";

const installMatchMedia = (initial: (query: string) => boolean) => {
  const listeners: Array<() => void> = [];
  const media = {
    matches: false,
    media: "",
    onchange: null,
    addEventListener: (_t: string, cb: () => void) => {
      listeners.push(cb);
    },
    removeEventListener: (_t: string, cb: () => void) => {
      const i = listeners.indexOf(cb);
      if (i >= 0) listeners.splice(i, 1);
    },
    addListener: () => undefined,
    removeListener: () => undefined,
    dispatchEvent: () => true,
  };
  let evaluated = false;
  vi.stubGlobal("matchMedia", (query: string) => {
    media.media = query;
    if (!evaluated) {
      media.matches = initial(query);
      evaluated = true;
    }
    return media;
  });
  return {
    setMatches: (value: boolean) => {
      media.matches = value;
      for (const cb of [...listeners]) cb();
    },
    listenerCount: () => listeners.length,
  };
};

describe("useMediaQuery", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("отдаёт начальное совпадение и обновляется по change", () => {
    const control = installMatchMedia(() => true);
    const { result, unmount } = renderHook(() =>
      useMediaQuery("(max-width: 768px)")
    );
    expect(result.current).toBe(true);
    expect(control.listenerCount()).toBeGreaterThan(0);

    act(() => control.setMatches(false));
    expect(result.current).toBe(false);

    unmount();
    expect(control.listenerCount()).toBe(0);
  });

  it("useIsMobile/useIsTablet/useIsDesktop запрашивают свои брейкпоинты", () => {
    installMatchMedia(
      query => query.includes("768px") && query.startsWith("(max")
    );
    const mobile = renderHook(() => useIsMobile());
    expect(mobile.result.current).toBe(true);

    installMatchMedia(
      query => query.includes("1024px") && !query.includes("max-width: 768px")
    );
    const desktop = renderHook(() => useIsDesktop());
    expect(desktop.result.current).toBe(true);
    const tablet = renderHook(() => useIsTablet());
    expect(tablet.result.current).toBe(true);
  });
});
