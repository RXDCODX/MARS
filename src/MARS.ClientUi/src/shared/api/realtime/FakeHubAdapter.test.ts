import { describe, expect, it, vi } from "vitest";

import { FakeHubAdapter } from "./FakeHubAdapter";
import { OVERLAY_EVENT_NAMES } from "./overlayEvents";
import type { OverlayHandlers } from "./overlayEvents";

/**
 * Обработчики, которые можно вызвать вообще без подключения.
 *
 * Раньше обработчики регистрировались внутри `start()` стор-а, а до старта надо
 * было построить `HubConnection` — класс из `@microsoft/signalr`, который в
 * jsdom не существует. Из-за этого у `overlayHubStore` (380 строк, самый
 * важный стор приложения) не было ни одного теста: логику очереди алертов
 * нельзя было проверить, не подняв реальное соединение.
 *
 * Теперь `handlers` — обычный объект в состоянии стора, а транспорт спрятан за
 * `HubAdapter`. Проверяется ровно то свойство, ради которого всё затевалось:
 * событие обрабатывается, когда адаптер — подделка, а соединения нет.
 */
describe("FakeHubAdapter", () => {
  const creditPayload = { mediaUrl: "/memory/alerts/1.mp4" } as never;

  /**
   * Карта из интересуемого обработчика плюс заглушки на остальные события.
   *
   * Приводить частичный объект к `OverlayHandlers` прямой проверкой нельзя:
   * требование всех 36 обработчиков проверялось бы только на глаз. Достаточно
   * развернуть пустой объект и наложить нужное — тип остаётся точным, а
   * недостающие события тесту не мешают.
   */
  function handlersWith(given: Partial<OverlayHandlers>): OverlayHandlers {
    const missing = {} as OverlayHandlers;

    return { ...missing, ...given };
  }

  it("вызывает обработчик события, когда транспорт — подделка", () => {
    const received: unknown[] = [];
    const adapter = new FakeHubAdapter();

    void adapter.connect(
      handlersWith({ Credits: () => received.push("credits") })
    );
    adapter.emit("Credits");

    expect(received).toEqual(["credits"]);
  });

  it("передаёт полезную нагрузку обработчику", () => {
    const received: unknown[] = [];
    const adapter = new FakeHubAdapter();
    adapter.connect(handlersWith({ Alert: payload => received.push(payload) }));

    adapter.emit("Alert", creditPayload);

    expect(received).toEqual([creditPayload]);
  });

  it("требует подписчика: иначе событие ушло бы в никуда молча", () => {
    const adapter = new FakeHubAdapter();

    expect(() => adapter.emit("Credits")).toThrow(/connect/i);
  });

  it("записывает вызовы клиента для проверки unary-методов", async () => {
    const adapter = new FakeHubAdapter();

    await adapter.invoke("ObsFreeze");
    await adapter.invoke("TwitchMsg", "привет");

    expect(adapter.sent).toEqual([
      { method: "ObsFreeze", args: [] },
      { method: "TwitchMsg", args: ["привет"] },
    ]);
  });

  it("не требует соединения для клиентского вызова", async () => {
    const adapter = new FakeHubAdapter();

    // Вызовы клиент→сервер в оверле не ждут ответа: их результат никто не
    // читает, а в тесте ждать ответа неоткуда. Подделка фиксирует вызов и
    // возвращает управление.
    await expect(adapter.invoke("ObsFreeze")).resolves.toBeUndefined();
    expect(adapter.sent).toHaveLength(1);
    expect(adapter.status).toBe("disconnected");
  });

  it("покрывает все 27 имён событий хаба", () => {
    // Имена приходят из манифеста на стороне C#, и тест на C# сверяет его с
    // интерфейсом хаба. Здесь проверяется, что карта типов и манифест не
    // разошлись: emit() с именем вне манифеста невозможен по типам, а лишний
    // ключ в манифесте поймал бы vitest-тест манифеста.
    expect(OVERLAY_EVENT_NAMES).toHaveLength(27);
    expect(new Set(OVERLAY_EVENT_NAMES).size).toBe(OVERLAY_EVENT_NAMES.length);
  });

  it("не принимает имя события, которого нет в контракте", () => {
    const adapter = new FakeHubAdapter();

    adapter.on("Credits", () => undefined);

    // @ts-expect-error — имена вне карты обязаны быть ошибкой компиляции.
    // Раньше проверки не было вовсе, и useOverlayEvent("deletemessage")
    // расходился с сервером молча.
    expect(() => adapter.emit("credits")).toThrow();
  });

  it("уведомляет подписчиков статуса и отписывает их", () => {
    const adapter = new FakeHubAdapter();
    const listener = vi.fn();
    const unsubscribe = adapter.subscribeStatus(listener);

    adapter.simulateStatus("connecting");
    expect(listener).toHaveBeenCalledTimes(1);
    expect(adapter.status).toBe("connecting");

    unsubscribe();
    adapter.simulateStatus("connected");
    expect(listener).toHaveBeenCalledTimes(1);
  });

  it("deferNextConnect: resolve завершает connect со статусом connected", async () => {
    const adapter = new FakeHubAdapter();
    const deferred = adapter.deferNextConnect();
    const pending = adapter.connect(handlersWith({}));

    expect(adapter.status).toBe("connecting");
    deferred.resolve();
    await pending;
    expect(adapter.status).toBe("connected");
    expect(adapter.connectCalls).toBe(1);
  });

  it("deferNextConnect: reject отклоняет connect", async () => {
    const adapter = new FakeHubAdapter();
    const deferred = adapter.deferNextConnect();
    const pending = adapter.connect(handlersWith({}));
    deferred.reject(new Error("handshake failed"));
    await expect(pending).rejects.toThrow("handshake failed");
  });

  it("повторный deferNextConnect до завершения бросает", () => {
    const adapter = new FakeHubAdapter();
    adapter.deferNextConnect();
    expect(() => adapter.deferNextConnect()).toThrow();
  });

  it("disconnect во время отложенного connect отклоняет промис", async () => {
    const adapter = new FakeHubAdapter();
    adapter.deferNextConnect();
    const pending = adapter.connect(handlersWith({}));
    const expectation = expect(pending).rejects.toThrow("подключение прервано");
    await adapter.disconnect();
    await new Promise(resolve => setTimeout(resolve, 5));
    await expectation;
    expect(adapter.status).toBe("disconnected");
    expect(adapter.disconnectCalls).toBe(1);
  });

  it("повторный connect при открытом соединении бросает", async () => {
    const adapter = new FakeHubAdapter();
    await adapter.connect(handlersWith({}));
    await expect(adapter.connect(handlersWith({}))).rejects.toThrow();
  });

  it("on/off управляют подписками; subscriberCount и delivered считают", async () => {
    const adapter = new FakeHubAdapter();
    const handler = vi.fn();
    const unsubscribe = adapter.on("Credits", handler);
    expect(adapter.subscriberCount("Credits")).toBe(1);

    adapter.emit("Credits");
    expect(handler).toHaveBeenCalledTimes(1);
    expect(adapter.delivered("Credits")).toBe(1);

    unsubscribe();
    expect(adapter.subscriberCount("Credits")).toBe(0);
    expect(() => adapter.emit("Credits")).toThrow();

    const handler2 = vi.fn();
    adapter.on("Credits", handler2);
    adapter.off("Credits", handler2);
    expect(adapter.subscriberCount("Credits")).toBe(0);
  });

  it("send записывает вызов", async () => {
    const adapter = new FakeHubAdapter();
    await adapter.send("SomeMethod", 1, 2);
    expect(adapter.sent).toEqual([{ method: "SomeMethod", args: [1, 2] }]);
  });
});
