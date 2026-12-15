import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useCachedResource } from "./useCachedResource";

describe("useCachedResource", () => {
  beforeEach(() => {
    globalThis.localStorage.clear();
  });

  it("returns the cached snapshot before the server answers", async () => {
    globalThis.localStorage.setItem(
      "mars:cache:demo",
      JSON.stringify({ data: "cached", savedAt: Date.now() })
    );

    const fetcher = vi.fn().mockResolvedValue("fresh");
    const { result } = renderHook(() => useCachedResource("demo", fetcher));

    expect(result.current.data).toBe("cached");
    expect(result.current.stale).toBe(true);

    await waitFor(() => {
      expect(result.current.data).toBe("fresh");
    });
    expect(result.current.stale).toBe(false);
  });

  it("keeps the cached snapshot when the request fails", async () => {
    globalThis.localStorage.setItem(
      "mars:cache:demo",
      JSON.stringify({ data: "cached", savedAt: Date.now() })
    );

    const fetcher = vi.fn().mockRejectedValue(new Error("offline"));
    const { result } = renderHook(() => useCachedResource("demo", fetcher));

    await waitFor(() => {
      expect(result.current.error?.message).toBe("offline");
    });

    expect(result.current.data).toBe("cached");
  });

  it("writes a successful response to localStorage", async () => {
    const fetcher = vi.fn().mockResolvedValue("fresh");
    const { result } = renderHook(() => useCachedResource("demo", fetcher));

    await waitFor(() => {
      expect(result.current.data).toBe("fresh");
    });

    const stored = globalThis.localStorage.getItem("mars:cache:demo");
    expect(stored).not.toBeNull();
    expect(JSON.parse(stored!)).toMatchObject({ data: "fresh" });
  });

  it("refresh перезапрашивает данные", async () => {
    const fetcher = vi
      .fn()
      .mockResolvedValueOnce("first")
      .mockResolvedValueOnce("second");
    const { result } = renderHook(() => useCachedResource("demo", fetcher));

    await waitFor(() => expect(result.current.data).toBe("first"));
    act(() => result.current.refresh());
    await waitFor(() => expect(result.current.data).toBe("second"));
    expect(fetcher).toHaveBeenCalledTimes(2);
  });

  it("pollMs перезапрашивает по интервалу на видимой вкладке и пропускает на hidden", async () => {
    vi.useFakeTimers();
    try {
      const fetcher = vi.fn().mockResolvedValue("v");
      renderHook(() => useCachedResource("demo", fetcher, { pollMs: 1000 }));
      await vi.waitFor(() => expect(fetcher).toHaveBeenCalledTimes(1));

      await vi.advanceTimersByTimeAsync(1000);
      await vi.waitFor(() => expect(fetcher).toHaveBeenCalledTimes(2));

      Object.defineProperty(document, "visibilityState", {
        value: "hidden",
        configurable: true,
      });
      await vi.advanceTimersByTimeAsync(2000);
      expect(fetcher).toHaveBeenCalledTimes(2);
    } finally {
      Object.defineProperty(document, "visibilityState", {
        value: "visible",
        configurable: true,
      });
      vi.useRealTimers();
    }
  });

  it("битый кеш игнорируется, loading пока данных нет", async () => {
    globalThis.localStorage.setItem("mars:cache:demo", "{not json");
    const fetcher = vi.fn().mockResolvedValue("fresh");
    const { result } = renderHook(() => useCachedResource("demo", fetcher));
    expect(result.current.data).toBeUndefined();
    expect(result.current.loading).toBe(true);
    await waitFor(() => expect(result.current.data).toBe("fresh"));

    globalThis.localStorage.setItem(
      "mars:cache:demo2",
      JSON.stringify({ nope: true })
    );
    const second = renderHook(() =>
      useCachedResource("demo2", vi.fn().mockResolvedValue("x"))
    );
    expect(second.result.current.data).toBeUndefined();
  });

  it("не-Error rejection оборачивается в Error", async () => {
    const fetcher = vi.fn().mockRejectedValue("plain failure");
    const { result } = renderHook(() => useCachedResource("demo", fetcher));
    await waitFor(() => expect(result.current.error).toBeInstanceOf(Error));
    expect(result.current.error?.message).toBe("plain failure");
  });

  it("при unmount сигнал фетчера абортится", () => {
    let signal: AbortSignal | undefined;
    const fetcher = vi.fn((sig: AbortSignal) => {
      signal = sig;
      return new Promise<string>(() => undefined);
    });
    const { unmount } = renderHook(() => useCachedResource("demo", fetcher));
    expect(signal?.aborted).toBe(false);
    unmount();
    expect(signal?.aborted).toBe(true);
  });
});

describe("useCachedResource — pollMs<=0", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("не ставит интервал при pollMs=0", async () => {
    const fetcher = vi.fn().mockResolvedValue("v");
    const { result } = renderHook(() =>
      useCachedResource("demo", fetcher, { pollMs: 0 })
    );
    await waitFor(() => expect(result.current.data).toBe("v"));
    expect(fetcher).toHaveBeenCalledTimes(1);
  });
});
