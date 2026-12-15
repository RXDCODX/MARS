import { afterEach, describe, expect, it, vi } from "vitest";

import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import {
  overlayEventSubscriberCount,
  resetOverlayEventBus,
} from "@/shared/api/realtime/overlayEventBus";
import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

import { useMikuMondayStore } from "./mikuMondayStore";

/**
 * Стор понедельника Miku.
 *
 * Тест закрывает два отказа ревью. Стор строил своё соединение склейкой строки
 * `${import.meta.env.VITE_BASE_PATH}hubs/overlay`: при незаданной переменной это
 * давало `undefinedhubs/overlay`, и адрес отличался от общего оверлейного
 * соединения. А `stop` разрывал адаптер, который не создавал, то есть уводил
 * оверлей у всех остальных компонентов страницы.
 */
describe("стор понедельника Miku", () => {
  afterEach(() => {
    resetOverlayEventBus();
    useOverlayHubStore.getState().reset();
    useMikuMondayStore.getState().reset();
  });

  it("переиспользует уже подключённый оверлейный адаптер", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);

    await useMikuMondayStore.getState().start();

    // Второе соединение к тому же хабу означало бы, что событие MikuMonday
    // приходит в отдельный сокет, а не в тот, которым слушает оверлей.
    expect(useMikuMondayStore.getState().status).toBe("connected");
    // Общий адаптер уже подключён: повторный connect не нужен и недопустим.
    expect(shared.connectCalls).toBe(1);
  });

  it("ждёт оверлейный адаптер, если он поднимется позже", async () => {
    // Порядок на стенде: React выполняет эффекты детей раньше родительских,
    // поэтому MikuMondayController может смонтироваться раньше, чем владелец
    // оверлейного соединения положит адаптер в реестр. Чтение реестра один раз
    // давало null, и стор поднимал второе соединение к тому же хабу.
    useOverlayHubStore.getState().reset();

    const started = useMikuMondayStore.getState().start();
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);

    await started;

    expect(useMikuMondayStore.getState().status).toBe("connected");
    // Своего соединения не строилось: общий стор подключил shared.
    expect(shared.connectCalls).toBe(1);
  });

  it("отказ при запросе треков не глушит алерты", async () => {
    const shared = new FakeHubAdapter();
    // Метода MikuMondayTracks у хаба нет — так и на стенде.
    vi.spyOn(shared, "send").mockRejectedValue(
      new Error("Unknown hub method 'MikuMondayTracks'")
    );
    vi.spyOn(console, "warn").mockImplementation(() => undefined);
    await useOverlayHubStore.getState().start(shared);

    await useMikuMondayStore.getState().start();

    // Раньше отказ уносил с собой подписку на MikuMonday, и на /MikuMonday
    // алерты не приходили никогда — при зелёном индикаторе подключения.
    shared.emitEvent("MikuMonday", {
      id: "alert-9",
      selectedTrack: { id: "track-9", number: 9, title: "Трек" },
      twitchUser: { twitchId: "9", displayName: "Стример" },
    });

    expect(useMikuMondayStore.getState().currentAlert?.id).toBe("alert-9");
  });

  it("получает MikuMonday через общий оверлейный хаб", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();

    shared.emitEvent("MikuMonday", {
      id: "alert-1",
      selectedTrack: {
        id: "track-1",
        number: 1,
        title: "Трек",
      },
      twitchUser: {
        twitchId: "42",
        displayName: "Стример",
      },
    });

    expect(useMikuMondayStore.getState().currentAlert?.id).toBe("alert-1");
  });

  it("сбрасывает currentAlert при reset", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();

    shared.emitEvent("MikuMonday", {
      id: "alert-reset",
      selectedTrack: { id: "track-reset", number: 2, title: "Сброс" },
      twitchUser: { twitchId: "43", displayName: "Стример" },
    });

    expect(useMikuMondayStore.getState().currentAlert).toBeDefined();

    useMikuMondayStore.getState().reset();

    // Иначе следующий такой же трек от того же зрителя считается дубликатом
    // и второй алерт после «Очистить → Активировать» не показывается.
    expect(useMikuMondayStore.getState().currentAlert).toBeUndefined();
    expect(useMikuMondayStore.getState().status).toBe("idle");
  });

  it("не разрывает чужое соединение при остановке", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);

    await useMikuMondayStore.getState().start();
    await useMikuMondayStore.getState().stop();

    // MikuMonday не владеет соединением: его остановка не закрывает общий хаб.
    expect(shared.disconnectCalls).toBe(0);
    expect(useMikuMondayStore.getState().status).toBe("idle");
  });

  it("сбрасывает currentAlert и error при stop, а не только в reset", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();

    shared.emitEvent("MikuMonday", {
      id: "alert-stop",
      selectedTrack: { id: "track-stop", number: 3, title: "Стоп" },
      twitchUser: { twitchId: "44", displayName: "Стример" },
    });

    useMikuMondayStore.setState({ error: "Ошибка запроса треков" });

    await useMikuMondayStore.getState().stop();

    // reset() в продакшене не вызывается: оверлей размонтируется через stop().
    // Без очистки здесь старый алерт переживает размонтирование, и следующий
    // такой же трек отбрасывается как дубликат.
    expect(useMikuMondayStore.getState().currentAlert).toBeUndefined();
    expect(useMikuMondayStore.getState().error).toBeUndefined();
    expect(useMikuMondayStore.getState().status).toBe("idle");
    expect(useMikuMondayStore.getState().adapter).toBeUndefined();
    expect(overlayEventSubscriberCount("MikuMonday")).toBe(0);
  });

  it("снимает свою подписку при остановке", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);

    await useMikuMondayStore.getState().start();

    const before = useMikuMondayStore.getState().alerts.length;

    await useMikuMondayStore.getState().stop();

    // После остановки событие не должно попадать в стор: подписка обязана быть
    // снята, а не остаться на адаптере навсегда.
    expect(overlayEventSubscriberCount("MikuMonday")).toBe(0);
    expect(useMikuMondayStore.getState().alerts.length).toBe(before);
  });

  const makeAlert = (id: string, trackId: string, twitchId: string) =>
    ({
      id,
      selectedTrack: { id: trackId, number: 1, title: "Трек" },
      twitchUser: { twitchId, displayName: "Стример" },
    }) as never;

  it("повторный start при живом подключении не плодит подписок", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();

    await useMikuMondayStore.getState().start();

    expect(useMikuMondayStore.getState().status).toBe("connected");
    expect(overlayEventSubscriberCount("MikuMonday")).toBe(1);
  });

  it("start при уже ошибочном оверлее сразу ставит статус error", async () => {
    useOverlayHubStore.getState().reset();
    useMikuMondayStore.getState().reset();
    useOverlayHubStore.setState({ status: "error" });

    await useMikuMondayStore.getState().start();

    expect(useMikuMondayStore.getState().status).toBe("error");
    expect(useMikuMondayStore.getState().error).toBe(
      "Не удалось подключиться"
    );
    expect(useMikuMondayStore.getState().isConnected).toBe(false);
  });

  it("invoke делегирует в подключённый оверлейный хаб", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();

    await useMikuMondayStore.getState().invoke("SomeMethod", 1, "x");

    expect(shared.sent).toContainEqual({
      method: "SomeMethod",
      args: [1, "x"],
    });
  });

  it("invoke при неподключённом хабе сначала стартует стор, затем падает в invoke оверлея", async () => {
    useOverlayHubStore.getState().reset();
    useMikuMondayStore.getState().reset();

    await expect(
      useMikuMondayStore.getState().invoke("SomeMethod")
    ).rejects.toThrow("до start()");
    expect(useMikuMondayStore.getState().status).toBe("connecting");
  });

  it("decrementAvailableTrack списывает трек, а при нуле перезапрашивает список", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();
    useMikuMondayStore.setState({ availableTracksCount: 2 });

    await useMikuMondayStore.getState().decrementAvailableTrack();
    expect(useMikuMondayStore.getState().availableTracksCount).toBe(1);

    await useMikuMondayStore.getState().decrementAvailableTrack();
    expect(useMikuMondayStore.getState().availableTracksCount).toBe(0);
    expect(shared.sent).toContainEqual({
      method: "DecrementAvailableMikuTrack",
      args: [],
    });
    // После нуля список перезапрашивается уже через fetchAvailableTracks.
    expect(
      shared.sent.filter(entry => entry.method === "MikuMondayTracks").length
    ).toBeGreaterThanOrEqual(2);
  });

  it("decrementAvailableTrack не ходит в хаб при нуле и без подключения", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();
    useMikuMondayStore.setState({ availableTracksCount: 0 });
    const sentBefore = shared.sent.length;

    await useMikuMondayStore.getState().decrementAvailableTrack();
    expect(shared.sent.length).toBe(sentBefore);

    useMikuMondayStore.setState({ availableTracksCount: 5 });
    useOverlayHubStore.getState().reset();
    await useMikuMondayStore.getState().decrementAvailableTrack();
    expect(useMikuMondayStore.getState().availableTracksCount).toBe(5);
  });

  it("decrementAvailableTrack при отказе хаба ставит error и пробрасывает ошибку", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();
    useMikuMondayStore.setState({ availableTracksCount: 3 });
    vi.spyOn(shared, "send").mockRejectedValueOnce(new Error("hub down"));

    await expect(
      useMikuMondayStore.getState().decrementAvailableTrack()
    ).rejects.toThrow("hub down");
    expect(useMikuMondayStore.getState().error).toBe("hub down");
    expect(useMikuMondayStore.getState().availableTracksCount).toBe(3);
  });

  it("fetchAvailableTracks без подключения ничего не запрашивает, а не-Error отказ даёт запасной текст", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();

    vi.spyOn(shared, "send").mockRejectedValueOnce("boom" as never);
    vi.spyOn(console, "warn").mockImplementation(() => undefined);
    await useMikuMondayStore.getState().fetchAvailableTracks();
    expect(useMikuMondayStore.getState().error).toBe("Ошибка получения треков");

    useOverlayHubStore.getState().reset();
    const sentBefore = shared.sent.length;
    await useMikuMondayStore.getState().fetchAvailableTracks();
    expect(shared.sent.length).toBe(sentBefore);
  });

  it("предупреждает о некорректной форме payload и не ставит алерт", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();
    const warn = vi.spyOn(console, "warn").mockImplementation(() => undefined);

    shared.emitEvent("MikuMonday", { id: "bad-1" });

    expect(warn).toHaveBeenCalledWith(
      expect.stringContaining("Некорректная форма payload"),
      expect.objectContaining({ id: "bad-1" })
    );
    expect(useMikuMondayStore.getState().currentAlert).toBeUndefined();
  });

  it("подписка на статус оверлея переводит стор в error и обратно в idle", async () => {
    const shared = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(shared);
    await useMikuMondayStore.getState().start();
    expect(useMikuMondayStore.getState().status).toBe("connected");

    useOverlayHubStore.setState({ status: "error" });
    expect(useMikuMondayStore.getState().status).toBe("error");
    expect(useMikuMondayStore.getState().error).toBe("Не удалось подключиться");
    expect(useMikuMondayStore.getState().isConnected).toBe(false);

    useOverlayHubStore.setState({ status: "disconnected" } as never);
    expect(useMikuMondayStore.getState().status).toBe("idle");

    useOverlayHubStore.setState({ status: "connected" });
    expect(useMikuMondayStore.getState().status).toBe("connected");
  });

  it("отбрасывает дубликат алерта и ставит второй алерт в очередь", () => {
    const warn = vi.spyOn(console, "warn").mockImplementation(() => undefined);
    const store = useMikuMondayStore.getState();

    store.handleIncomingAlert(makeAlert("a1", "t1", "u1"));
    store.handleIncomingAlert(makeAlert("a1-dup", "t1", "u1"));

    expect(warn).toHaveBeenCalledWith(
      expect.stringContaining("дубликат алерта"),
      expect.anything()
    );
    expect(useMikuMondayStore.getState().currentAlert?.id).toBe("a1");
    expect(useMikuMondayStore.getState().alerts).toHaveLength(0);

    store.handleIncomingAlert(makeAlert("a2", "t2", "u2"));
    expect(useMikuMondayStore.getState().alerts).toHaveLength(1);
    expect(useMikuMondayStore.getState().alerts[0]?.id).toBe("a2");
  });

  it("dequeueCurrent двигает очередь, опустошает её и clearQueue сбрасывает всё", () => {
    vi.spyOn(console, "debug").mockImplementation(() => undefined);
    const store = useMikuMondayStore.getState();

    store.handleIncomingAlert(makeAlert("a1", "t1", "u1"));
    store.handleIncomingAlert(makeAlert("a2", "t2", "u2"));

    store.dequeueCurrent();
    expect(useMikuMondayStore.getState().currentAlert?.id).toBe("a2");
    expect(useMikuMondayStore.getState().alerts).toHaveLength(0);

    store.dequeueCurrent();
    expect(useMikuMondayStore.getState().currentAlert).toBeUndefined();
    expect(useMikuMondayStore.getState().isAlertShowing).toBe(false);

    store.handleIncomingAlert(makeAlert("a3", "t3", "u3"));
    store.handleIncomingAlert(makeAlert("a4", "t4", "u4"));
    store.clearQueue();
    expect(useMikuMondayStore.getState().currentAlert).toBeUndefined();
    expect(useMikuMondayStore.getState().alerts).toHaveLength(0);
    expect(useMikuMondayStore.getState().isAlertShowing).toBe(false);
  });
});
