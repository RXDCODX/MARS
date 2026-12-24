import "@testing-library/jest-dom/vitest";

const hubMock = vi.hoisted(() => {
  const acquired: Record<string, (payload: unknown) => void>[] = [];
  const adapter = {
    status: "connected",
    subscribeStatus: vi.fn(() => () => {}),
    connect: vi.fn().mockResolvedValue(undefined),
    send: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
    on: vi.fn(() => () => {}),
    off: vi.fn(),
  };
  return {
    acquired,
    connection: {
      acquire: vi.fn(
        (handlers?: Record<string, (payload: unknown) => void>) => {
          const entry = handlers ?? {};
          acquired.push(entry);
          return () => {
            const index = acquired.indexOf(entry);
            if (index >= 0) acquired.splice(index, 1);
          };
        }
      ),
      start: vi.fn().mockResolvedValue(adapter),
      stop: vi.fn().mockResolvedValue(undefined),
      current: vi.fn(() => adapter),
    },
    emit(name: string, payload: unknown) {
      for (const handlers of [...acquired]) {
        handlers[name]?.(payload);
      }
    },
  };
});

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: hubMock.connection,
  scoreboardConnection: hubMock.connection,
  steamConnection: hubMock.connection,
}));

import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  findRootStateWrite,
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import {
  LAYOUT_QUERY_KEY,
  LAYOUT_STORAGE_KEY,
  useSelectedLayout,
} from "../Player/layouts/useSelectedLayout";
import {
  OVERLAY_QUERY_KEY,
  OVERLAY_STORAGE_KEY,
  useSelectedOverlay,
} from "../StreamOverlay/variants/useSelectedOverlay";
import { readServerTheme, SOUND_REQUEST_LAYOUT_STATE } from "./serverTheme";
import {
  readInitialTheme,
  type ThemePreferenceDefinition,
} from "./themePreference";

let transport: RootStateTransport;

const resetEnvironment = () => {
  history.replaceState(null, "", "/");
  localStorage.clear();
  transport.reset();
  hubMock.connection.acquire.mockClear();
  hubMock.connection.start.mockClear();
};

describe("тема пульта", () => {
  beforeEach(() => {
    transport = installRootStateTransport();
    resetEnvironment();
  });

  afterEach(() => {
    transport.restore();
    resetEnvironment();
  });

  it("бэкенд важнее localStorage и обновляет кэш", async () => {
    localStorage.setItem(LAYOUT_STORAGE_KEY, "fanzine");
    transport.setDetail("hud");

    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("fanzine");

    await waitFor(() => expect(result.current.layout).toBe("hud"));

    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("hud");
  });

  it("адрес важнее бэкенда и localStorage", async () => {
    history.replaceState(null, "", `/?${LAYOUT_QUERY_KEY}=bento`);
    localStorage.setItem(LAYOUT_STORAGE_KEY, "fanzine");
    transport.setDetail("hud");

    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("bento");

    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
    });

    expect(result.current.layout).toBe("bento");
    expect(transport.request).not.toHaveBeenCalled();
  });

  it("если бэкенд недоступен, работает на localStorage", async () => {
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    localStorage.setItem(LAYOUT_STORAGE_KEY, "rail");
    transport.request.mockRejectedValue(new Error("offline"));

    const { result } = renderHook(() => useSelectedLayout());

    await waitFor(() =>
      expect(transport.request).toHaveBeenCalledWith(
        expect.objectContaining({
          url: "/api/ConstantOverride/SOUND_REQUEST_LAYOUT",
        })
      )
    );

    expect(result.current.layout).toBe("rail");
    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("rail");
    errorSpy.mockRestore();
  });

  it("поздний ответ сервера не перетирает выбор пользователя", async () => {
    let resolveDetail: ((response: { data: unknown }) => void) | undefined;

    transport.request.mockImplementation(config => {
      if (config.method === "POST") {
        return Promise.resolve({ data: { success: true } });
      }

      return new Promise(resolve => {
        resolveDetail = resolve;
      });
    });

    const { result } = renderHook(() => useSelectedLayout());

    act(() => result.current.setLayout("bento"));

    await act(async () => {
      resolveDetail?.({
        data: {
          success: true,
          data: {
            key: "SOUND_REQUEST_LAYOUT",
            value: "hud",
            description: "",
          },
        },
      });
      await Promise.resolve();
    });

    expect(result.current.layout).toBe("bento");
    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("bento");
  });

  it("игнорирует значение из бэкенда вне реестра", async () => {
    transport.setDetail("rainbow");

    const { result } = renderHook(() => useSelectedLayout());

    await waitFor(() => expect(transport.request).toHaveBeenCalled());

    await act(async () => {
      await Promise.resolve();
    });

    expect(result.current.layout).toBe("classic");
    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBeNull();
  });

  it("выбор пишется в бэкенд, localStorage и адрес", async () => {
    const { result } = renderHook(() => useSelectedLayout());

    act(() => result.current.setLayout("deck"));

    expect(result.current.layout).toBe("deck");
    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("deck");
    expect(new URL(location.href).searchParams.get(LAYOUT_QUERY_KEY)).toBe(
      "deck"
    );

    await waitFor(() =>
      expect(findRootStateWrite(transport, "SOUND_REQUEST_LAYOUT")).toEqual(
        expect.objectContaining({
          key: "SOUND_REQUEST_LAYOUT",
          value: "deck",
        })
      )
    );
  });

  it("live RootStateChanged обновляет тему, адрес и localStorage", async () => {
    const { result } = renderHook(() => useSelectedLayout());

    act(() => {
      hubMock.emit("RootStateChanged", {
        name: "SOUND_REQUEST_LAYOUT",
        value: "hud",
        changeKind: "updated",
      });
    });

    expect(result.current.layout).toBe("hud");
    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("hud");
    expect(new URL(location.href).searchParams.get(LAYOUT_QUERY_KEY)).toBe(
      "hud"
    );
    expect(hubMock.connection.acquire).toHaveBeenCalledWith(
      expect.objectContaining({ RootStateChanged: expect.any(Function) })
    );
  });

  it("live-событие с чужим или неизвестным значением игнорируется", async () => {
    const { result } = renderHook(() => useSelectedLayout());

    act(() => {
      hubMock.emit("RootStateChanged", {
        name: "SOUND_REQUEST_OVERLAY_VARIANT",
        value: "split-panel",
      });
      hubMock.emit("RootStateChanged", {
        name: "SOUND_REQUEST_LAYOUT",
        value: "rainbow",
      });
    });

    expect(result.current.layout).toBe("classic");
  });

  it("storage-событие соседней вкладки обновляет тему и адрес", async () => {
    const { result } = renderHook(() => useSelectedLayout());

    act(() => {
      window.dispatchEvent(
        new StorageEvent("storage", {
          key: LAYOUT_STORAGE_KEY,
          newValue: "deck",
        })
      );
    });

    expect(result.current.layout).toBe("deck");
    expect(new URL(location.href).searchParams.get(LAYOUT_QUERY_KEY)).toBe(
      "deck"
    );
  });
});

describe("тема оверлея", () => {
  beforeEach(() => {
    transport = installRootStateTransport();
    resetEnvironment();
  });

  afterEach(() => {
    transport.restore();
    resetEnvironment();
  });

  it("бэкенд важнее localStorage", async () => {
    localStorage.setItem(OVERLAY_STORAGE_KEY, "classic");
    transport.setDetail("split-panel");

    const { result } = renderHook(() => useSelectedOverlay());

    await waitFor(() => expect(result.current.variant).toBe("split-panel"));
  });

  it("адрес важнее бэкенда", async () => {
    history.replaceState(null, "", `/?${OVERLAY_QUERY_KEY}=ticker`);
    transport.setDetail("split-panel");

    const { result } = renderHook(() => useSelectedOverlay());

    expect(result.current.variant).toBe("ticker");

    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
    });

    expect(result.current.variant).toBe("ticker");
  });

  it("выбор пишется в бэкенд", async () => {
    const { result } = renderHook(() => useSelectedOverlay());

    act(() => result.current.setVariant("minimal-chip"));

    await waitFor(() =>
      expect(
        findRootStateWrite(transport, "SOUND_REQUEST_OVERLAY_VARIANT")
      ).toEqual(
        expect.objectContaining({
          key: "SOUND_REQUEST_OVERLAY_VARIANT",
          value: "minimal-chip",
        })
      )
    );
  });

  it("live RootStateChanged переключает вариант оверлея", async () => {
    const { result } = renderHook(() => useSelectedOverlay());

    act(() => {
      hubMock.emit("RootStateChanged", {
        name: "SOUND_REQUEST_OVERLAY_VARIANT",
        value: "ticker",
      });
    });

    expect(result.current.variant).toBe("ticker");
    expect(new URL(location.href).searchParams.get(OVERLAY_QUERY_KEY)).toBe(
      "ticker"
    );
  });
});

describe("чтение темы из ConstantOverride", () => {
  beforeEach(() => {
    transport = installRootStateTransport();
    resetEnvironment();
  });

  afterEach(() => {
    transport.restore();
    resetEnvironment();
  });

  it("«переменная не найдена» — штатное отсутствие, без console.error", async () => {
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    transport.request.mockRejectedValue(
      new Error("Переменная с именем 'SoundRequestLayout' не найдена")
    );

    await expect(
      readServerTheme(SOUND_REQUEST_LAYOUT_STATE)
    ).resolves.toBeNull();
    expect(errorSpy).not.toHaveBeenCalled();

    errorSpy.mockRestore();
  });

  it("HTTP 404 тоже считается отсутствием", async () => {
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    transport.request.mockRejectedValue({
      isAxiosError: true,
      response: { status: 404 },
    });

    await expect(
      readServerTheme(SOUND_REQUEST_LAYOUT_STATE)
    ).resolves.toBeNull();
    expect(errorSpy).not.toHaveBeenCalled();

    errorSpy.mockRestore();
  });

  it("сетевая ошибка логируется", async () => {
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    transport.request.mockRejectedValue(new Error("Network Error"));

    await expect(
      readServerTheme(SOUND_REQUEST_LAYOUT_STATE)
    ).resolves.toBeNull();
    expect(errorSpy).toHaveBeenCalledTimes(1);

    errorSpy.mockRestore();
  });

  it("пустое значение считается отсутствующим", async () => {
    transport.setDetail("");

    await expect(
      readServerTheme(SOUND_REQUEST_LAYOUT_STATE)
    ).resolves.toBeNull();
  });
});

describe("readInitialTheme и popstate", () => {
  beforeEach(() => {
    transport = installRootStateTransport();
    resetEnvironment();
  });

  afterEach(() => {
    transport.restore();
    resetEnvironment();
  });

  const definition: ThemePreferenceDefinition<string> = {
    server: SOUND_REQUEST_LAYOUT_STATE,
    storageKey: "test-theme-key",
    queryKey: "theme",
    defaultValue: "classic",
    isValid: (value): value is string =>
      typeof value === "string" && ["classic", "hud", "deck"].includes(value),
  };

  it("query важнее localStorage, localStorage важнее дефолта", () => {
    expect(readInitialTheme(definition)).toBe("classic");

    localStorage.setItem("test-theme-key", "hud");
    expect(readInitialTheme(definition)).toBe("hud");

    history.replaceState(null, "", "/?theme=deck");
    expect(readInitialTheme(definition)).toBe("deck");

    // Некорректное query-значение пропускается к localStorage.
    history.replaceState(null, "", "/?theme=rainbow");
    expect(readInitialTheme(definition)).toBe("hud");
  });

  it("переход по истории (popstate) переключает значение хука", async () => {
    const { result } = renderHook(() => useSelectedLayout());
    expect(result.current.layout).toBe("classic");

    await act(async () => {
      history.replaceState(null, "", `/?${LAYOUT_QUERY_KEY}=hud`);
      window.dispatchEvent(new PopStateEvent("popstate"));
      await Promise.resolve();
    });
    expect(result.current.layout).toBe("hud");

    await act(async () => {
      history.replaceState(null, "", "/");
      window.dispatchEvent(new PopStateEvent("popstate"));
      await Promise.resolve();
    });
    expect(result.current.layout).toBe("classic");
  });
});
