import type { HubAdapter } from "./hubAdapter";
import { signalrDebugEnabled } from "./signalrDebug";

/**
 * Подключение к одному хабу: адаптер, его жизненный цикл и идемпотентный старт.
 *
 * Раньше каждый стор и хук строил `HubConnection` сам, и получалось четыре
 * копии одного и того же: `connection` в состоянии zustand (из-за чего подделку
 * положить было некуда) плюс ручной `start`, который при повторном вызове
 * создавал второе соединение. StrictMode вызывает эффекты дважды, так что
 * второе соединение было не гипотезой.
 *
 * Здесь адаптер лежит в замыкании, `start` переиспользует уже подключённый, а
 * параллельные вызовы ждут одно и то же обещание: иначе два компонента,
 * смонтированные одновременно, открыли бы два сокета на один хаб.
 */
export type HubConnection = {
  /**
   * Подключается, если ещё не подключён. Повторный вызов не создаёт второе
   * соединение, а возвращает то же обещание.
   *
   * Обработчики передаются при подключении. На уже подключённом адаптере они
   * цепляются через `on`, и это не приводит к двойной доставке: `on` добавляет
   * подписчика, а не заменяет карту `connect`.
   *
   * Снимать такие подписки должен владелец, и для этого есть `acquire`:
   * отписка от `start` живёт вместе с соединением. Потребителю, который
   * размонтируется раньше хаба, нужен `acquire(handlers)`, а не `start(handlers)`.
   */
  start: (
    handlers?: Record<string, (payload: never) => void>
  ) => Promise<HubAdapter>;

  /**
   * Забирает владение соединением и возвращает отписку от владения.
   *
   * На один хаб соединение одно, а потребителей несколько: пульт и видеоэкран
   * читают один сокет очереди звуковых запросов, а табло и экран трека — по
   * одному своему. Раньше размонтирование одного закрывало соединение у другого,
   * и тот оставался с мёртвым адаптером при живом на вид плеере.
   *
   * Через маршруты два потребителя на сокет не попадают: `SoundRequestLauncher` рендерит
   * ровно один из трёх. Модель владения нужна не ради этого, а ради порядка
   * эффектов в StrictMode и ради будущего, где экраны смонтируются рядом.
   *
   * Отписка безопасна в любом порядке и многократно: StrictMode вызывает
   * эффекты дважды, то есть пара acquire/release может пройти вхолостую.
   */
  acquire: (handlers?: Record<string, (payload: never) => void>) => () => void;

  /** Отключается и забывает адаптер. Повторный вызов безопасен. */
  stop: () => Promise<void>;
  /** Подключённый адаптер или `null`. */
  current: () => HubAdapter | null;
};

export function createHubConnection(create: () => HubAdapter): HubConnection {
  let connected: HubAdapter | null = null;
  let pending: Promise<HubAdapter> | null = null;
  let owners = 0;

  /**
   * Владелец ушёл, пока канала ещё не существовало — ни подключённого, ни
   * рукопожатия. Закрывать тут нечего, но и открывать канал этому потребителю
   * не надо: в StrictMode порядок «cleanup → effect» означает, что следующий
   * `start` уже никому не нужен.
   *
   * Отдельный признак, потому что по одному счётчику владельцев его не отличить
   * от законного одиночного `start` без владельца: в обоих случаях владельцев
   * ноль. Различать приходится по тому, уходил ли кто-то вообще.
   */
  let ownerLeftBeforeChannel = false;

  /**
   * Карты обработчиков владельцев, ещё не подцепленные к адаптеру.
   *
   * Нужно из-за порядка: `acquire` с обработчиками вызывают обычно раньше, чем
   * кто-то открыл канал, — так работает любой хук. Если в этот момент адаптера
   * нет, обработчики некуда цеплять, а молча выбросить их нельзя: событие просто
   * не пришло бы никогда, и это выглядело бы как «хаб подключён, всё тихо».
   */
  const unattached: {
    handlers?: Record<string, (payload: never) => void>;
    detach: (() => void)[] | null;
  }[] = [];

  /**
   * Вешает обработчики на уже подключённый адаптер.
   *
   * Отдельный путь нужен из-за реального отказа: соединение общее на хаб, а
   * подписчиков несколько, и поздний приходит вторым. Раньше `start` на
   * подключённом соединении просто возвращал адаптер, не регистрируя ничего,
   * — второй подписчик молча терял свои события при полностью «зелёном»
   * подключении. Теперь его обработчики цепляются к тому же адаптеру.
   */
  const attach = (
    adapter: HubAdapter,
    handlers?: Record<string, (payload: never) => void>
  ): (() => void)[] => {
    if (handlers === undefined) {
      return [];
    }

    // Регистрация через `on`, а не через карту `connect`: переподключать уже
    // открытый канал нельзя, а вот дописать подписчика — можно, и настоящий
    // транспорт так же принимает `on` после старта.
    //
    // Отписки возвращаются и хранятся у владельца. Раньше они выбрасывались, и
    // каждый вход на страницу с хабом добавлял ещё один обработчик на уже
    // подключённый адаптер: событие обрабатывалось N раз, а список замыканий
    // размонтированных хуков рос без ограничений.
    return Object.entries(handlers).map(([event, handler]) =>
      (
        adapter.on as unknown as (
          event: string,
          handler: (payload: unknown) => void
        ) => () => void
      )(event, handler as unknown as (payload: unknown) => void)
    );
  };

  /**
   * Цепляет карты, отданные владельцами до подключения.
   *
   * Вызывается сразу после того, как адаптер стал текущим, — то есть до того,
   * как `start` разошлётся вызывающим. Иначе событие успело бы прийти раньше
   * подписки, и первый ответ сервера потерялся бы.
   */
  const attachPending = (adapter: HubAdapter): void => {
    for (const entry of [...unattached]) {
      entry.detach = attach(adapter, entry.handlers);
    }
  };

  /**
   * Закрывает соединение и сбрасывает владение.
   *
   * Отдельной функцией, а не методом литерала: `acquire` вызывает её из своей
   * отписки, а в литерале имя ещё не объявлено.
   */
  const stop = async (): Promise<void> => {
    if (signalrDebugEnabled()) {
      // eslint-disable-next-line no-console
      console.debug("[HubConnection] stopping");
    }
    const adapter = connected;
    connected = null;
    owners = 0;
    ownerLeftBeforeChannel = false;

    // Подписки снятого соединения больше нечего держать: адаптер закрыт, и его
    // карта недостижима. Отписки потребителей при этом остаются действительными
    // до их вызова — они снимают обработчики у уже закрытого адаптера, что
    // безвредно и не даёт счётчику уйти в минус.
    unattached.length = 0;

    if (adapter !== null) {
      await adapter.disconnect();
    }
  };

  return {
    start: async (handlers?: Record<string, (payload: never) => void>) => {
      if (connected !== null) {
        attach(connected, handlers);

        return connected;
      }

      if (pending !== null) {
        const adapter = await pending;
        attach(adapter, handlers);

        return adapter;
      }

      if (signalrDebugEnabled()) {
        // eslint-disable-next-line no-console
        console.info(`[HubConnection] starting (owners=${owners})`);
      }

      const adapter = create();

      // Старт без владельца — законный одиночный хаб, и такой канал закрывать
      // нельзя. «Кому принадлежит этот канал» решается здесь, до рукопожатия,
      // иначе после него счётчик уже не отличит ушедшего владельца от
      // законного одиночного старта.
      const requestedByOwner = owners > 0 || ownerLeftBeforeChannel;
      ownerLeftBeforeChannel = false;

      pending = adapter
        .connect(handlers as never)
        .then(() => {
          connected = adapter;

          if (signalrDebugEnabled()) {
            // eslint-disable-next-line no-console
            console.info("[HubConnection] connected");
          }

          if (requestedByOwner && owners === 0) {
            if (signalrDebugEnabled()) {
              // eslint-disable-next-line no-console
              console.debug(
                "[HubConnection] owner left during handshake — stopping"
              );
            }
            // Владелец, ради которого канал открывался, ушёл пока шло
            // рукопожатие: только что открытый сокет ему не нужен и висел бы до
            // перезагрузки страницы.
            //
            // Оба значения читаются здесь, а не запоминаются флагом в момент
            // отписки. Флаг замораживал решение: владелец, взявший соединение в
            // промежутке, не учитывался, и открытый канал закрывался под ним —
            // детерминированно на /scoreboard, /player и /video-screen, где
            // порядок «эффект → cleanup → эффект» в StrictMode совпадает с этим
            // интервалом. Второе следствие было хуже: отказ рукопожатия оставлял
            // флаг взведённым, и следующий успешный канал закрывался сразу —
            // после перезапуска Gateway у /player оставался мёртвый адаптер.
            void stop();
          } else {
            attachPending(adapter);
          }

          return adapter;
        })
        .catch(error => {
          if (signalrDebugEnabled()) {
            // eslint-disable-next-line no-console
            console.error("[HubConnection] connect failed", error);
          }
          throw error;
        })
        .finally(() => {
          pending = null;
        });

      return pending;
    },

    acquire: (handlers?: Record<string, (payload: never) => void>) => {
      owners += 1;
      let released = false;

      const entry = { handlers, detach: null as (() => void)[] | null };

      if (connected !== null && handlers !== undefined) {
        entry.detach = attach(connected, handlers);
      } else if (handlers !== undefined) {
        // Канала ещё нет: карта ждёт подключения и цепляется сама в `start`.
        unattached.push(entry);
      }

      return () => {
        // Отписка должна быть идемпотентной: StrictMode и повторный cleanup
        // вызывают её дважды, а счётчик не должен уйти в минус и закрыть
        // соединение у живого потребителя.
        if (released) {
          return;
        }

        released = true;
        owners -= 1;

        const detach = entry.detach ?? [];
        entry.detach = null;

        // Удаляется по индексу, а не через `splice(indexOf(...))`: запись могла
        // не попасть в массив вовсе (владелец без обработчиков), и `indexOf`
        // дал бы -1, а `splice(-1, 1)` снёс бы последнюю чужую запись.
        const pendingIndex = unattached.indexOf(entry);
        if (pendingIndex >= 0) {
          unattached.splice(pendingIndex, 1);
        }

        for (const unsubscribe of detach) {
          unsubscribe();
        }

        // Закрывается и когда подключение ещё идёт. Проверка «connected не null»
        // молча пропускала отписку во время рукопожатия: канал доезжал и жил без
        // владельцев, а следующий потребитель получал адаптер с чужими
        // обработчиками на том же сокете.
        if (owners === 0) {
          if (connected !== null) {
            void stop();
          } else if (pending === null) {
            // Канала нет вообще: тот, кто его открыл, уже ушёл. Отмечаем, чтобы
            // следующий `start` не поднял сокет впустую.
            ownerLeftBeforeChannel = true;
          }
          // Пока рукопожатие не дошло до конца, решение принимается в его
          // `.then`: к тому моменту счётчик владельцев мог снова вырасти.
        }
      };
    },

    stop,

    current: () => connected,
  };
}
