import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { useAsyncResource } from "./useAsyncResource";

describe("useAsyncResource", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("показывает loading=true изначально", () => {
    const fetcher = vi.fn(() => new Promise<string>(() => undefined));
    const { result } = renderHook(() => useAsyncResource(fetcher, []));

    expect(result.current.loading).toBe(true);
    expect(result.current.data).toBeUndefined();
    expect(result.current.error).toBeNull();
  });

  it("возвращает data после успешного разрешения", async () => {
    const fetcher = vi.fn(() => Promise.resolve("ok"));
    const { result } = renderHook(() => useAsyncResource(fetcher, []));

    await waitFor(() => expect(result.current.loading).toBe(false));

    expect(result.current.data).toBe("ok");
    expect(result.current.error).toBeNull();
    expect(fetcher).toHaveBeenCalledTimes(1);
  });

  it("возвращает error при отклонении", async () => {
    const fetcher = vi.fn(() => Promise.reject(new Error("boom")));
    const { result } = renderHook(() => useAsyncResource(fetcher, []));

    await waitFor(() => expect(result.current.loading).toBe(false));

    expect(result.current.data).toBeUndefined();
    expect(result.current.error).toBeInstanceOf(Error);
    expect(result.current.error?.message).toBe("boom");
  });

  it("нормализует не-Error отклонение в Error", async () => {
    const fetcher = vi.fn(() => Promise.reject("raw"));
    const { result } = renderHook(() => useAsyncResource(fetcher, []));

    await waitFor(() => expect(result.current.loading).toBe(false));

    expect(result.current.error).toBeInstanceOf(Error);
    expect(result.current.error?.message).toBe("raw");
  });

  it("retry повторно запускает fetcher", async () => {
    const fetcher = vi.fn(() => Promise.resolve("ok"));
    const { result } = renderHook(() => useAsyncResource(fetcher, []));

    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(fetcher).toHaveBeenCalledTimes(1);

    act(() => {
      result.current.retry();
    });

    await waitFor(() => expect(fetcher).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.data).toBe("ok");
  });

  it("отменяет запрос при размонтировании", () => {
    let captured: AbortSignal | null = null;
    const fetcher = vi.fn((signal: AbortSignal) => {
      captured = signal;
      return new Promise<string>(() => undefined);
    });

    const { unmount } = renderHook(() => useAsyncResource(fetcher, []));
    expect(captured).not.toBeNull();
    expect(captured!.aborted).toBe(false);

    unmount();

    expect(captured!.aborted).toBe(true);
  });

  it("повторно запускается при изменении deps", async () => {
    const { result, rerender } = renderHook(
      ({ dep }: { dep: number }) =>
        useAsyncResource(() => Promise.resolve(dep), [dep]),
      { initialProps: { dep: 1 } }
    );

    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.data).toBe(1);

    rerender({ dep: 2 });

    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.data).toBe(2);
  });

  it("abort отменяет текущий запрос и снимает loading", async () => {
    let captured: AbortSignal | null = null;
    const fetcher = vi.fn((signal: AbortSignal) => {
      captured = signal;
      return new Promise<string>(() => undefined);
    });

    const { result } = renderHook(() => useAsyncResource(fetcher, []));
    expect(result.current.loading).toBe(true);

    act(() => {
      result.current.abort();
    });

    expect(captured!.aborted).toBe(true);
    expect(result.current.loading).toBe(false);
  });

  it("не перезаписывает актуальный результат устаревшим (гонка)", async () => {
    const deferreds: Array<{
      resolve: (value: string) => void;
    }> = [];

    const fetcher = vi.fn((_signal: AbortSignal) => {
      let resolveFn!: (value: string) => void;
      const promise = new Promise<string>((resolve) => {
        resolveFn = resolve;
      });
      deferreds.push({ resolve: resolveFn });
      return promise;
    });

    const { result, rerender } = renderHook(
      ({ dep }: { dep: number }) => useAsyncResource(() => fetcher(new AbortController().signal), [dep]),
      { initialProps: { dep: 1 } }
    );

    // второй запрос (новый dep) стартует, отменяя первый
    rerender({ dep: 2 });

    // разрешаем «устаревший» первый запрос — он не должен перезаписать
    deferreds[0].resolve("stale");
    // разрешаем актуальный
    deferreds[1].resolve("fresh");

    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.data).toBe("fresh");
  });
});