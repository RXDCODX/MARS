import { act, render } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type {
  MediaCookiesHealthDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";

import {
  HEALTH_REFRESH_INTERVAL_MS,
  type MediaCookiesHealthState,
  useMediaCookiesHealth,
} from "./useMediaCookiesHealth";

const envelope = <T,>(result: T) => ({
  success: true,
  result,
  errorMessage: undefined,
  statusCode: 200,
});

const healthDto = (marker: string): MediaCookiesHealthDto => ({
  providers: [],
  databaseAvailable: true,
  databaseMessage: marker,
});

const deferred = <T,>() => Promise.withResolvers<T>();

const originalVisibility = Object.getOwnPropertyDescriptor(
  document,
  "visibilityState"
);

const setVisibility = (value: DocumentVisibilityState) => {
  Object.defineProperty(document, "visibilityState", {
    configurable: true,
    get: () => value,
  });
};

const renderHealthHook = (api: YouTubeCookiesApi) => {
  const stateRef: { current?: MediaCookiesHealthState } = {};
  const Harness = ({ reloadKey }: { reloadKey: number }) => {
    const current = useMediaCookiesHealth({ api, reloadKey });

    stateRef.current = current;

    return (
      <div data-testid="health-state">
        {current.health?.databaseMessage ?? "no-data"}:
        {current.loading ? "loading" : "idle"}:
        {current.error?.message ?? "no-error"}
      </div>
    );
  };

  const view = render(<Harness reloadKey={0} />);

  return {
    stateRef,
    view,
    rerenderWithKey: (reloadKey: number) =>
      view.rerender(<Harness reloadKey={reloadKey} />),
  };
};

const flushPromises = async () => {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
    await Promise.resolve();
  });
};

afterEach(() => {
  if (originalVisibility) {
    Object.defineProperty(document, "visibilityState", originalVisibility);
  } else {
    Reflect.deleteProperty(document, "visibilityState");
  }
  vi.useRealTimers();
});

describe("useMediaCookiesHealth", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("загружает состояние и опрашивает его каждые 15 секунд на видимой вкладке", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const getHealth = vi.fn().mockResolvedValue(envelope(healthDto("first")));
    const api = { getHealth } as unknown as YouTubeCookiesApi;

    const { stateRef } = renderHealthHook(api);

    await flushPromises();
    expect(getHealth).toHaveBeenCalledTimes(1);
    expect(getHealth).toHaveBeenCalledWith(
      expect.objectContaining({ signal: expect.any(AbortSignal) })
    );
    expect(stateRef.current?.health?.databaseMessage).toBe("first");
    expect(stateRef.current?.loading).toBe(false);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(HEALTH_REFRESH_INTERVAL_MS);
    });
    expect(getHealth).toHaveBeenCalledTimes(2);
  });

  it("ставит поллинг на паузу на скрытой вкладке и возобновляет на видимой", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const getHealth = vi.fn().mockResolvedValue(envelope(healthDto("ok")));
    const api = { getHealth } as unknown as YouTubeCookiesApi;

    renderHealthHook(api);
    await flushPromises();
    expect(getHealth).toHaveBeenCalledTimes(1);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(HEALTH_REFRESH_INTERVAL_MS);
    });
    expect(getHealth).toHaveBeenCalledTimes(2);

    setVisibility("hidden");
    await act(async () => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(HEALTH_REFRESH_INTERVAL_MS * 3);
    });
    expect(getHealth).toHaveBeenCalledTimes(2);

    setVisibility("visible");
    await act(async () => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(HEALTH_REFRESH_INTERVAL_MS);
    });
    expect(getHealth).toHaveBeenCalledTimes(3);
  });

  it("не запускает фоновый опрос, если вкладка изначально скрыта", async () => {
    setVisibility("hidden");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const getHealth = vi.fn().mockResolvedValue(envelope(healthDto("ok")));
    const api = { getHealth } as unknown as YouTubeCookiesApi;

    renderHealthHook(api);
    await flushPromises();
    expect(getHealth).toHaveBeenCalledTimes(1);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(HEALTH_REFRESH_INTERVAL_MS * 2);
    });
    expect(getHealth).toHaveBeenCalledTimes(1);
  });

  it("отменяет предыдущий запрос и игнорирует устаревший ответ", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const first = deferred<ReturnType<typeof envelope>>();
    const second = deferred<ReturnType<typeof envelope>>();
    const getHealth = vi
      .fn()
      .mockReturnValueOnce(first.promise)
      .mockReturnValueOnce(second.promise);
    const api = { getHealth } as unknown as YouTubeCookiesApi;

    const { stateRef } = renderHealthHook(api);
    await flushPromises();
    expect(getHealth).toHaveBeenCalledTimes(1);

    const firstSignal = (getHealth.mock.calls[0][0] as { signal: AbortSignal })
      .signal;

    await act(async () => {
      await vi.advanceTimersByTimeAsync(HEALTH_REFRESH_INTERVAL_MS);
    });
    expect(getHealth).toHaveBeenCalledTimes(2);
    expect(firstSignal.aborted).toBe(true);

    await act(async () => {
      second.resolve(envelope(healthDto("second")));
      await Promise.resolve();
    });
    expect(stateRef.current?.health?.databaseMessage).toBe("second");
    expect(stateRef.current?.loading).toBe(false);

    await act(async () => {
      first.reject(new Error("Устаревшая ошибка"));
      await Promise.resolve();
    });
    expect(stateRef.current?.health?.databaseMessage).toBe("second");
    expect(stateRef.current?.error).toBeUndefined();
  });

  it("сохраняет последние данные при ошибке фонового обновления", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const getHealth = vi
      .fn()
      .mockResolvedValueOnce(envelope(healthDto("first")))
      .mockRejectedValueOnce(new Error("Сеть недоступна"));
    const api = { getHealth } as unknown as YouTubeCookiesApi;

    const { stateRef } = renderHealthHook(api);
    await flushPromises();
    expect(stateRef.current?.health?.databaseMessage).toBe("first");

    await act(async () => {
      await vi.advanceTimersByTimeAsync(HEALTH_REFRESH_INTERVAL_MS);
    });

    expect(stateRef.current?.health?.databaseMessage).toBe("first");
    expect(stateRef.current?.error?.message).toBe("Сеть недоступна");
    expect(stateRef.current?.loading).toBe(false);
  });

  it("перезагружает состояние при смене reloadKey", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const getHealth = vi.fn().mockResolvedValue(envelope(healthDto("first")));
    const api = { getHealth } as unknown as YouTubeCookiesApi;

    const { rerenderWithKey, stateRef } = renderHealthHook(api);
    await flushPromises();
    expect(getHealth).toHaveBeenCalledTimes(1);
    expect(stateRef.current?.health?.databaseMessage).toBe("first");

    rerenderWithKey(1);
    await flushPromises();
    expect(getHealth).toHaveBeenCalledTimes(2);
    expect(stateRef.current?.loading).toBe(false);
  });

  it("отменяет незавершённый запрос при размонтировании", async () => {
    setVisibility("visible");
    vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
    const pending = deferred<ReturnType<typeof envelope>>();
    const getHealth = vi.fn().mockReturnValue(pending.promise);
    const api = { getHealth } as unknown as YouTubeCookiesApi;

    const { view } = renderHealthHook(api);
    await flushPromises();
    expect(getHealth).toHaveBeenCalledTimes(1);
    const signal = (getHealth.mock.calls[0][0] as { signal: AbortSignal })
      .signal;

    expect(signal.aborted).toBe(false);
    view.unmount();
    expect(signal.aborted).toBe(true);

    await act(async () => {
      pending.reject(new Error("Прерванный запрос"));
      await Promise.resolve();
    });
  });
});
