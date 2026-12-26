import { beforeEach, describe, expect, it, vi } from "vitest";

import {
  getOverlayAdapter,
  setOverlayAdapter,
} from "@/shared/api/realtime/overlayHub";
import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import type { OverlayPayload } from "@/shared/api/realtime/overlayEvents";
import { useOverlayHubStore } from "./overlayHubStore";

/**
 * Стор очереди алертов оверлея — 380 строк, и до сих пор ни одного теста.
 *
 * Причина была в том, что `start()` стор-а строил `HubConnection` сам и
 * регистрировал обработчики внутри: чтобы узнать, что стор слушает, нужно было
 * вызвать `connection.start()`, а он открывает соединение. `HubConnection` при
 * этом класс, лежащий в типе состояния, — подделку в состояние не положить.
 *
 * Теперь транспорт вне стора, а `handlers` — обычный объект в состоянии.
 * Проверяется ровно то, что было недоступно: событие обрабатывается при
 * подключённой подделке, без SignalR и без сети.
 */
describe("useOverlayHubStore", () => {
  const waifuPayload = { name: "Акира" } as OverlayPayload;
  // Форма WaifuRollEvent с провода: waifu, displayName, color. Proto-поле называется
  // display_name, но AddMarsSignalR сериализует его в camelCase.
  // Поля host в протоколе нет вовсе, и раньше фикстура держала выдуманную форму,
  // поэтому тест был зелёным на коде, который на стенде давал пустое имя.
  const displayNamePayload = "стример";

  beforeEach(() => {
    useOverlayHubStore.getState().reset();
  });

  it("кладёт WaifuRoll в очередь и показывает его, когда очередь свободна", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);
    adapter.emit("WaifuRoll", {
      waifu: waifuPayload,
      displayName: displayNamePayload,
    });

    const state = useOverlayHubStore.getState();

    expect(state.isConnected).toBe(true);
    expect(state.isWaifuShowing).toBe(true);
    expect(state.currentMessage?.waifu).toBe(waifuPayload);
    expect(state.currentMessage?.displayName).toBe("стример");
  });

  it("не показывает второй алерт, пока первый на экране, а кладёт в очередь", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("WaifuRoll", {
      waifu: waifuPayload,
      displayName: displayNamePayload,
    });
    adapter.emit("WaifuRoll", {
      waifu: { name: "Мидори" } as OverlayPayload,
      displayName: displayNamePayload,
    });

    const state = useOverlayHubStore.getState();

    // На экране остаётся первый: смена картинки поверх текущей выглядела бы
    // как мигание.
    expect(state.currentMessage?.waifu).toBe(waifuPayload);
    expect(state.messages).toHaveLength(1);
  });

  it("продвигает очередь по кнопке", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("WaifuRoll", {
      waifu: waifuPayload,
      displayName: displayNamePayload,
    });
    adapter.emit("WaifuRoll", {
      waifu: { name: "Мидори" } as OverlayPayload,
      displayName: displayNamePayload,
    });

    useOverlayHubStore.getState().dequeueCurrent();

    const state = useOverlayHubStore.getState();

    expect(state.currentMessage?.waifu).toEqual({ name: "Мидори" });
    expect(state.messages).toHaveLength(0);
  });

  it("не создаёт второе соединение при повторном start", async () => {
    // Четыре компонента вызывают startHub() в useEffect, а StrictMode вызывает
    // эффекты дважды. Если бы каждый вызов создавал свой адаптер, на странице
    // висело бы несколько соединений, и обработчики стора зарегистрировались
    // бы на каждом — одно событие пришло бы на очередь четыре раза.
    const first = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(first);
    await useOverlayHubStore.getState().start(first);

    expect(first.status).toBe("connected");
  });

  it("не начинает второе подключение при параллельном start", async () => {
    // Гонка, найденная ревью: `connected` присваивается до await, поэтому на
    // маршруте `/waifu`, где ребенок и родитель попадают в одну пачку пассивных
    // эффектов, два вызова доходили до одного адаптера. Настоящий SignalR второй
    // такой вызов отвергает («Cannot start a HubConnection that is not in the
    // 'Disconnected' state»), а catch обнулял адаптер — и все подписки документа
    // оставались без хаба при зелёном индикаторе.
    let releaseConnect = () => undefined as void;
    const adapter = new FakeHubAdapter();
    let connectCalls = 0;

    adapter.connect = vi.fn(() => {
      connectCalls += 1;

      return new Promise<void>(resolve => {
        releaseConnect = () => resolve();
      });
    }) as unknown as typeof adapter.connect;

    useOverlayHubStore.getState().reset();

    const first = useOverlayHubStore.getState().start(adapter);
    const second = useOverlayHubStore.getState().start(adapter);

    releaseConnect();
    await Promise.all([first, second]);

    // Подключение одно, и обработчики стора зарегистрированы на нём один раз —
    // иначе каждый оверлейный алерт ложился бы в очередь дважды.
    expect(connectCalls).toBe(1);
  });

  it("поднимается заново после stop, начатого до завершения connect", async () => {
    // Регрессия: `stop` не сбрасывал гвард подключения, и второй `start`
    // возвращал умирающее обещание вместо нового соединения.
    //
    // Настоящий SignalR на `stop()` во время рукопожатия не подвешивает start, а
    // отвергает его с AbortError — это и повторяет подделка. Порядок «эффект →
    // cleanup → эффект» в StrictMode детерминирован, так что окно возникает на
    // каждой загрузке в dev-сборке, а в production — при переходе между
    // OBS-экранами, пока Gateway ещё не ответил.
    const first = new FakeHubAdapter();
    first.deferNextConnect();

    useOverlayHubStore.getState().reset();

    const opening = useOverlayHubStore.getState().start(first);
    await useOverlayHubStore.getState().stop();

    // Отказ старого рукопожатия прилетает уже после нового старта.
    await expect(opening).rejects.toThrow();

    // Второй старт обязан поднять новый адаптер, и он обязан уцелеть.
    const second = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(second);

    const state = useOverlayHubStore.getState();

    expect(second.connectCalls).toBe(1);
    expect(state.isConnected).toBe(true);
    expect(state.status).toBe("connected");
    expect(getOverlayAdapter()).toBe(second);
  });

  it("отказ старого рукопожатия не затирает новое соединение", async () => {
    // Регрессия раунда восемь. Сброс гварда в `stop` позволял построить второе
    // соединение, но обещание первого не умирало: его `.catch` безусловно
    // обнулял `connected` и ставил `status: "error"`, а `.finally` снимал гвард
    // нового подключения. Итог — зелёный `isConnected` при пустом реестре, и
    // второе соединение оставалось подключённым на сервере.
    //
    // Отказ первого рукопожатия приходит позже следующего старта — как в бою:
    // AbortError идёт через несколько `await` внутри signalr.
    const first = new FakeHubAdapter();
    first.deferNextConnect();

    useOverlayHubStore.getState().reset();

    const opening = useOverlayHubStore.getState().start(first);
    await useOverlayHubStore.getState().stop();

    // Новое соединение поднимается раньше, чем приходит отказ старого.
    const second = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(second);

    await expect(opening).rejects.toThrow();

    const state = useOverlayHubStore.getState();

    // Новое соединение живо: реестр на месте, статус честный, и третьего
    // подключения не понадобится — гвард у нового старта на месте.
    expect(getOverlayAdapter()).toBe(second);
    expect(state.status).toBe("connected");
    expect(state.isConnected).toBe(true);

    // И гвард не снят: повторный старт обязан переиспользовать живое соединение,
    // а не построить третье. Счётчик `connect` тут не сравнивается: настоящий
    // адаптер идемпотентен и на повторный `connect` отдаёт то же обещание, а
    // подделка честно считает каждый вызов.
    await useOverlayHubStore.getState().start();

    expect(getOverlayAdapter()).toBe(second);
    expect(useOverlayHubStore.getState().status).toBe("connected");
  });

  it("переиспользует подключённый адаптер вместо создания нового", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    // Второй вызов без аргумента обязан вернуть тот же адаптер. Создать новый
    // он не может: подписки компонентов висят на прежнем.
    await useOverlayHubStore.getState().start();

    const state = useOverlayHubStore.getState();

    expect(state.isConnected).toBe(true);
    expect(getOverlayAdapter()).toBe(adapter);
  });

  it("освобождает адаптер при stop, чтобы следующий start создал новый", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);
    await useOverlayHubStore.getState().stop();

    expect(getOverlayAdapter()).toBeNull();
    expect(adapter.status).toBe("disconnected");
  });

  it("возвращает статус в idle при остановке", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    expect(useOverlayHubStore.getState().status).toBe("connected");

    await useOverlayHubStore.getState().stop();

    const state = useOverlayHubStore.getState();

    expect(state.status).toBe("idle");
    expect(state.isConnected).toBe(false);
  });

  it("переходит в error, если подключение не удалось", async () => {
    const broken = new FakeHubAdapter();

    broken.connect = () => Promise.reject(new Error("нет связи с хабом"));

    await expect(useOverlayHubStore.getState().start(broken)).rejects.toThrow(
      "нет связи"
    );

    const state = useOverlayHubStore.getState();

    expect(state.status).toBe("error");
    expect(state.isConnected).toBe(false);
  });

  it("помечает нового вайфу при AddNewWaifu", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("AddNewWaifu", {
      waifu: waifuPayload,
      displayName: displayNamePayload,
    });

    expect(useOverlayHubStore.getState().currentMessage?.waifu).toEqual({
      name: "Акира",
      isAdded: true,
    });
  });

  it("AddNewWaifu сохраняет user, color и displayName", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("AddNewWaifu", {
      waifu: waifuPayload,
      displayName: displayNamePayload,
      color: "#ff8800",
      user: {
        displayName: "Зритель",
        profileImageUrl: "https://cdn.example/avatar.png",
        chatColor: "#00ff00",
      },
    } as never);

    const message = useOverlayHubStore.getState().currentMessage;

    expect(message?.displayName).toBe("стример");
    expect(message?.color).toBe("#ff8800");
    expect(message?.waifuHusband?.twitchUser).toMatchObject({
      displayName: "Зритель",
      profileImageUrl: "https://cdn.example/avatar.png",
      chatColor: "#00ff00",
    });
  });

  it("WaifuRoll переносит husband.twitchUser в waifuHusband", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("WaifuRoll", {
      waifu: waifuPayload,
      husband: {
        id: "husband-1",
        displayName: "Муж",
        avatarUrl: "https://cdn.example/husband.png",
        twitchUser: {
          displayName: "Зритель",
          profileImageUrl: "https://cdn.example/avatar.png",
          chatColor: "#00ff00",
        },
      },
    } as never);

    const message = useOverlayHubStore.getState().currentMessage;

    expect(message?.displayName).toBe("Зритель");
    expect(message?.color).toBe("#00ff00");
    expect(message?.waifuHusband?.twitchUser?.profileImageUrl).toBe(
      "https://cdn.example/avatar.png"
    );
  });

  it("помечает слияние при MergeWaifu", async () => {
    const adapter = new FakeHubAdapter();

    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("MergeWaifu", {
      waifu: waifuPayload,
      displayName: displayNamePayload,
    });

    expect(useOverlayHubStore.getState().currentMessage?.waifu).toEqual({
      name: "Акира",
      isMerged: true,
    });
  });

  it("ShowCurrentWife кладёт reminder с мужем", async () => {
    const adapter = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("ShowCurrentWife", {
      waifu: { id: "w1", name: "Rem" },
      husband: { id: "h1", displayName: "Муж" },
    } as never);

    const state = useOverlayHubStore.getState();
    expect(state.currentMessage?.isReminder).toBe(true);
    expect(state.currentMessage?.waifuHusband).toEqual({
      id: "h1",
      displayName: "Муж",
    });
  });

  it("FumoRoll/FrogRoll/MikuRoll кладут в свои очереди и dequeue продвигает", async () => {
    const adapter = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(adapter);

    adapter.emit("FumoRoll", {
      fumo: { id: "f1" },
      user: { displayName: "U1" },
    } as never);
    adapter.emit("FumoRoll", {
      fumo: { id: "f2" },
      user: { displayName: "U2" },
    } as never);
    let state = useOverlayHubStore.getState();
    expect(state.currentFumoMessage?.fumo).toEqual({ id: "f1" });
    expect(state.currentFumoMessage?.twitchUser).toEqual({
      displayName: "U1",
    });
    expect(state.fumoMessages).toHaveLength(1);
    expect(state.isFumoShowing).toBe(true);

    useOverlayHubStore.getState().dequeueFumoCurrent();
    state = useOverlayHubStore.getState();
    expect(state.currentFumoMessage?.fumo).toEqual({ id: "f2" });

    adapter.emit("FrogRoll", {
      frog: { pid: 7 },
      user: { displayName: "FrogFan" },
    } as never);
    state = useOverlayHubStore.getState();
    expect(state.currentFrogMessage?.frog).toEqual({ pid: 7 });
    useOverlayHubStore.getState().dequeueFrogCurrent();
    expect(useOverlayHubStore.getState().currentFrogMessage).toBeUndefined();
    expect(useOverlayHubStore.getState().isFrogShowing).toBe(false);

    adapter.emit("MikuRoll", {
      module: { id: "m1" },
      user: { displayName: "MikuFan" },
    } as never);
    state = useOverlayHubStore.getState();
    expect(state.currentMikuMessage?.mikuModule).toEqual({ id: "m1" });
    expect(state.currentMikuMessage?.twitchUser).toEqual({
      displayName: "MikuFan",
    });
    useOverlayHubStore.getState().dequeueMikuCurrent();
    expect(useOverlayHubStore.getState().isMikuShowing).toBe(false);
  });

  it("статус дисконнекта от адаптера сбрасывает соединение и адаптер реестра", async () => {
    const adapter = new FakeHubAdapter();
    await useOverlayHubStore.getState().start(adapter);
    expect(useOverlayHubStore.getState().isConnected).toBe(true);
    expect(getOverlayAdapter()).toBe(adapter);

    adapter.simulateStatus("disconnected");
    expect(useOverlayHubStore.getState().status).toBe("disconnected");
    expect(useOverlayHubStore.getState().isConnected).toBe(false);
    expect(getOverlayAdapter()).toBeNull();

    // устаревший адаптер больше не управляет стором
    adapter.simulateStatus("connected");
    expect(useOverlayHubStore.getState().isConnected).toBe(false);
    setOverlayAdapter(null);
  });
});
