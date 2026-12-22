import { HubConnectionState } from "@microsoft/signalr";
import { describe, expect, it, vi } from "vitest";

import { createHubConnection } from "./hubConnection";
import {
  createOverlayHubAdapter,
  createScoreboardHubAdapter,
  createSignalRHubAdapter,
  createSoundRequestHubAdapter,
  createSteamHubAdapter,
} from "./SignalRHubAdapter";

/**
 * Настоящий адаптер без сети: подменяется только `start` у соединения.
 *
 * Тест закрывает регрессию, которую не видели юнит-тесты на подделке: потребитель
 * стал забирать подписки через `acquire(handlers)` и звать `start()` без карты, а
 * `SignalRHubAdapter.connect` делал `Object.keys(handlers)` — и падал с
 * «Cannot convert undefined or null to object». На житом стенде это выглядело как
 * «хаб табло не подключается» на маршруте `/scoreboard-admin`, и поймал только
 * E2E.
 *
 * Здесь настоящий адаптер и настоящий `createHubConnection`, подменён ровно один
 * вызов — `start` у `HubConnection`.
 */
describe("настоящий адаптер хаба при подключении без карты", () => {
  /** Строит адаптер, у которого не запускается сеть, и возвращает его с остановкой. */
  const createOfflineAdapter = () => {
    const adapter = createSignalRHubAdapter("http://localhost:65535/hubs/test");
    const inner = adapter as unknown as {
      connection: { start: () => Promise<void>; stop: () => Promise<void> };
    };

    inner.connection.start = vi.fn(async () => undefined);
    inner.connection.stop = vi.fn(async () => undefined);

    return { adapter, inner };
  };

  it("открывает канал без обработчиков", async () => {
    const { adapter, inner } = createOfflineAdapter();

    // Ровно то, что делают пульт, видеоэкран и табло: подписки через acquire,
    // карты в start нет.
    await adapter.connect();

    expect(inner.connection.start).toHaveBeenCalledTimes(1);
  });

  it("открывает канал и с картой обработчиков", async () => {
    const { adapter, inner } = createOfflineAdapter();

    await adapter.connect({ Adhd: () => undefined } as never);

    expect(inner.connection.start).toHaveBeenCalledTimes(1);
  });

  it("не запускает соединение дважды при параллельном connect", async () => {
    // Гонка, найденная ревью: стор присваивал адаптер себе до await, и два
    // эффекта в одной пачке (ребёнок и родитель на маршруте /waifu) начинали
    // подключение параллельно. Второй `HubConnection.start()` отвергался с
    // «Cannot start a HubConnection that is not in the 'Disconnected' state»,
    // а catch в сторе обнулял адаптер, и все подписки документа оставались без
    // хаба при зелёном индикаторе.
    const { adapter, inner } = createOfflineAdapter();
    let releaseStart = () => undefined as void;

    inner.connection.start = vi.fn(
      () =>
        new Promise<void>(resolve => {
          releaseStart = () => resolve();
        })
    );

    const first = adapter.connect();
    const second = adapter.connect();

    releaseStart();
    await expect(first).resolves.toBeUndefined();
    await expect(second).resolves.toBeUndefined();

    // Старт канала ровно один, сколько бы вызывателей ни было.
    expect(inner.connection.start).toHaveBeenCalledTimes(1);
  });

  it("не считается подключённым после отключения", async () => {
    const { adapter, inner } = createOfflineAdapter();

    await adapter.connect();
    await adapter.disconnect();
    await adapter.connect();

    // Иначе тот же адаптер после stop() больше не поднялся бы: гвард на
    // «уже подключается» остался бы взведённым.
    expect(inner.connection.start).toHaveBeenCalledTimes(2);
  });

  it("выживает в сценарии соединения без карты", async () => {
    const { adapter, inner } = createOfflineAdapter();
    const connection = createHubConnection(() => adapter);

    // Ровно то, что делают пульт, видеоэкран и табло: подписки через acquire,
    // карты в start нет. Раньше здесь был TypeError.
    const release = connection.acquire({ Adhd: () => undefined });

    await expect(connection.start()).resolves.not.toBeNull();
    expect(inner.connection.start).toHaveBeenCalledTimes(1);

    release();
  });

  it("фабрики создают адаптеры с начальным статусом", () => {
    expect(createSignalRHubAdapter("http://localhost/hub").status).toBe(
      "disconnected"
    );
    expect(createOverlayHubAdapter().status).toBe("disconnected");
    expect(createScoreboardHubAdapter().status).toBe("disconnected");
    expect(createSoundRequestHubAdapter().status).toBe("disconnected");
    expect(createSteamHubAdapter().status).toBe("disconnected");
  });

  it("оверлейный адаптер переносит overlayRole из адреса страницы в URL хаба", () => {
    const adapterUrl = () =>
      (createOverlayHubAdapter() as unknown as { hubUrl: string }).hubUrl;

    window.history.replaceState({}, "", "/pyroalerts?overlayRole=primary");

    try {
      expect(adapterUrl()).toMatch(/\/hubs\/overlay\?overlayRole=primary$/);
    } finally {
      window.history.replaceState({}, "", "/");
    }

    // Без роли в адресе страницы подключение остаётся прежним.
    expect(adapterUrl()).toMatch(/\/hubs\/overlay$/);
  });

  it("invoke/send проксируют в соединение, on/off регистрируют и снимают", async () => {
    const { adapter, inner } = createOfflineAdapter();
    const conn = inner.connection as unknown as {
      invoke: ReturnType<typeof vi.fn>;
      on: ReturnType<typeof vi.fn>;
      off: ReturnType<typeof vi.fn>;
    };
    conn.invoke = vi.fn().mockResolvedValue("answer");
    conn.on = vi.fn();
    conn.off = vi.fn();
    await (adapter.invoke as (...args: unknown[]) => Promise<void>)(
      "UpdateAdhdConfig",
      {}
    );
    await expect(adapter.send("Method", 1)).resolves.toBe("answer");
    const handler = () => undefined;
    const unsubscribe = adapter.on("Adhd" as never, handler as never);
    unsubscribe();
    adapter.off("Adhd" as never, handler as never);
    expect(conn.invoke).toHaveBeenCalledTimes(2);
    expect(conn.on).toHaveBeenCalled();
    expect(conn.off).toHaveBeenCalled();
  });

  it("subscribeStatus: отписка убирает слушателя, повторный connect после disconnect работает", async () => {
    const { adapter } = createOfflineAdapter();
    const listener = vi.fn();
    const unsubscribe = adapter.subscribeStatus(listener);
    unsubscribe();
    await adapter.connect();
    await adapter.disconnect();
    await adapter.connect();
    expect(listener).not.toHaveBeenCalled();
  });

  it("первое рукопожатие повторяется после неудачи и затем подключается", async () => {
    vi.useFakeTimers();
    try {
      const { adapter, inner } = createOfflineAdapter();
      const start = vi
        .fn()
        .mockRejectedValueOnce(new Error("negotiate failed"))
        .mockResolvedValue(undefined);
      inner.connection.start = start;
      const pending = adapter.connect();
      await vi.waitFor(() => expect(start).toHaveBeenCalledTimes(1));
      await vi.advanceTimersByTimeAsync(5000);
      await pending;
      expect(start).toHaveBeenCalledTimes(2);
    } finally {
      vi.useRealTimers();
    }
  });

  it("connect() при уже Connected не стартует соединение повторно", async () => {
    // Включаем debug через localStorage до создания адаптера, чтобы
    // отработали и лог конструктора, и ветка already-connected.
    localStorage.setItem("mars:signalr-debug", "true");
    const debugSpy = vi.spyOn(console, "debug").mockImplementation(() => {});
    const infoSpy = vi.spyOn(console, "info").mockImplementation(() => {});
    try {
      const { adapter, inner } = createOfflineAdapter();
      Object.defineProperty(inner.connection, "state", {
        configurable: true,
        value: HubConnectionState.Connected,
      });
      await adapter.connect();
      expect(inner.connection.start).not.toHaveBeenCalled();
      expect(
        debugSpy.mock.calls.some(args =>
          String(args[0]).includes("already connected")
        )
      ).toBe(true);
      expect(adapter.status).toBe("connected");
    } finally {
      localStorage.removeItem("mars:signalr-debug");
      debugSpy.mockRestore();
      infoSpy.mockRestore();
    }
  });

  it("connect() при Connecting/Reconnecting игнорируется без start", async () => {
    localStorage.setItem("mars:signalr-debug", "true");
    const debugSpy = vi.spyOn(console, "debug").mockImplementation(() => {});
    try {
      for (const state of [
        HubConnectionState.Connecting,
        HubConnectionState.Reconnecting,
      ]) {
        const { adapter, inner } = createOfflineAdapter();
        Object.defineProperty(inner.connection, "state", {
          configurable: true,
          value: state,
        });
        await adapter.connect();
        expect(inner.connection.start).not.toHaveBeenCalled();
        expect(adapter.status).toBe(
          state === HubConnectionState.Connecting
            ? "connecting"
            : "reconnecting"
        );
      }
      expect(
        debugSpy.mock.calls.some(args =>
          String(args[0]).includes("handshake in progress")
        )
      ).toBe(true);
    } finally {
      localStorage.removeItem("mars:signalr-debug");
      debugSpy.mockRestore();
    }
  });

  it("повторный connect() во время хендшейка переиспользует тот же промис (debug-ветка)", async () => {
    localStorage.setItem("mars:signalr-debug", "true");
    const debugSpy = vi.spyOn(console, "debug").mockImplementation(() => {});
    try {
      const { adapter, inner } = createOfflineAdapter();
      let releaseStart = () => undefined as void;
      inner.connection.start = vi.fn(
        () =>
          new Promise<void>(resolve => {
            releaseStart = () => resolve();
          })
      );
      const first = adapter.connect();
      const second = adapter.connect();
      releaseStart();
      await expect(first).resolves.toBeUndefined();
      await expect(second).resolves.toBeUndefined();
      expect(inner.connection.start).toHaveBeenCalledTimes(1);
      expect(
        debugSpy.mock.calls.some(args =>
          String(args[0]).includes("reused in-flight")
        )
      ).toBe(true);
    } finally {
      localStorage.removeItem("mars:signalr-debug");
      debugSpy.mockRestore();
    }
  });

  it("onreconnecting/onreconnected/onclose уведомляют подписчиков статуса", () => {
    const { adapter, inner } = createOfflineAdapter();
    const listener = vi.fn();
    const unsubscribe = adapter.subscribeStatus(listener);

    // Адаптер регистрирует ровно один колбэк каждого вида на настоящем
    // HubConnection; дёргаем их из внутренних массивов SignalR-клиента.
    const conn = inner.connection as unknown as {
      _closedCallbacks: (() => void)[];
      _reconnectingCallbacks: (() => void)[];
      _reconnectedCallbacks: (() => void)[];
    };
    expect(conn._reconnectingCallbacks).toHaveLength(1);
    expect(conn._reconnectedCallbacks).toHaveLength(1);
    expect(conn._closedCallbacks).toHaveLength(1);

    conn._reconnectingCallbacks[0]!();
    conn._reconnectedCallbacks[0]!();
    conn._closedCallbacks[0]!();
    expect(listener).toHaveBeenCalledTimes(3);

    unsubscribe();
    conn._closedCallbacks[0]!();
    expect(listener).toHaveBeenCalledTimes(3);
  });

  it("disconnect во время ожидания повтора отменяет ретраи (stopped)", async () => {
    vi.useFakeTimers();
    try {
      const { adapter, inner } = createOfflineAdapter();
      const infoSpy = vi.spyOn(console, "info").mockImplementation(() => {});
      try {
        // Строковая ошибка: extractHttpStatus для не-объекта -> null.
        inner.connection.start = vi
          .fn()
          .mockRejectedValue("boom-string") as unknown as () => Promise<void>;
        const pending = adapter.connect();
        const assertion = expect(pending).rejects.toThrow("Connection stopped");
        await vi.waitFor(() =>
          expect(inner.connection.start).toHaveBeenCalledTimes(1)
        );
        await adapter.disconnect();
        await assertion;
        // После disconnect повторной попытки не было, хотя delay был взведён.
        expect(inner.connection.start).toHaveBeenCalledTimes(1);
        expect(inner.connection.stop).toHaveBeenCalledTimes(1);
      } finally {
        infoSpy.mockRestore();
      }
    } finally {
      vi.useRealTimers();
    }
  });

  it("исчерпание 5 попыток: отвергает и разбирает HTTP-статус из разных форм ошибки", async () => {
    vi.useFakeTimers();
    localStorage.setItem("mars:signalr-debug", "true");
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    const infoSpy = vi.spyOn(console, "info").mockImplementation(() => {});
    try {
      const { adapter, inner } = createOfflineAdapter();
      const start = vi
        .fn()
        .mockRejectedValueOnce(
          Object.assign(new Error("negotiate"), { statusCode: 503 })
        )
        .mockRejectedValueOnce(
          Object.assign(new Error("negotiate"), { status: 502 })
        )
        .mockRejectedValueOnce(
          Object.assign(new Error("negotiate"), { httpStatusCode: 404 })
        )
        .mockRejectedValueOnce(new Error("Status code '500'"))
        .mockRejectedValueOnce(new Error("503 Service Unavailable"));
      inner.connection.start = start as unknown as () => Promise<void>;

      const pending = adapter.connect();
      const assertion = expect(pending).rejects.toThrow(
        "503 Service Unavailable"
      );
      // 4 задержки по 5000мс между 5 попытками.
      await vi.advanceTimersByTimeAsync(20_000);
      await assertion;
      expect(start).toHaveBeenCalledTimes(5);
      // Debug-лог endpoint FAIL содержит HTTP-статус где он извлёкся.
      for (const fragment of [
        "(HTTP 503)",
        "(HTTP 502)",
        "(HTTP 404)",
        "(HTTP 500)",
      ]) {
        expect(
          errorSpy.mock.calls.some(args => String(args[0]).includes(fragment)),
          fragment
        ).toBe(true);
      }
    } finally {
      localStorage.removeItem("mars:signalr-debug");
      errorSpy.mockRestore();
      infoSpy.mockRestore();
      vi.useRealTimers();
    }
  });
});
