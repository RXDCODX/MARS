import { renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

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
});
