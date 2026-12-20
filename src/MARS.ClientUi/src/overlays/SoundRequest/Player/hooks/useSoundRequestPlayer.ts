import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import {
  BaseTrackInfo,
  PlayerState,
  PlayerStateStateEnum,
  PlayerStateVideoStateEnum,
  QueueItem,
  SoundRequest,
  VolumeUpdateResult,
} from "@/shared/api";
import { defaultApiConfig } from "@/shared/api/api-config";
import type { HubAdapter } from "@/shared/api/realtime/hubAdapter";
import { soundRequestConnection } from "@/shared/api/realtime/hubConnections";
import { useToastModal } from "@/shared/utils/ToastModal";

import { usePlayerStore } from "../stores/usePlayerStore";

import { parseDurationToSeconds } from "../utils";

import { readQueueItems } from "./queuePayload";

/**
 * Хук для управления SoundRequest плеером
 * Содержит всю общую логику управления плеером
 */
export const useSoundRequestPlayer = () => {
  const [playerState, setPlayerState] = useState<PlayerState | null>(null);
  const [queue, setQueue] = useState<QueueItem[]>([]);
  const [history, setHistory] = useState<QueueItem[]>([]);

  const { showToast } = useToastModal();
  const soundRequestApi = useMemo(() => new SoundRequest(defaultApiConfig), []);
  const connectionReference = useRef<HubAdapter | null>(null);

  // Ref'ы latest-value mailbox для громкости: пока идёт один SetVolume,
  // новые значения только перезаписывают последнее и отправляются после ответа.
  const desiredVolumeReference = useRef<number | null>(null);
  const volumeSendInFlightReference = useRef(false);
  const minAcceptedVolumeRevisionReference = useRef(0);
  const isMountedReference = useRef(true);

  // Ref для актуального состояния плеера (чтобы избежать зависимости в useCallback)
  const playerStateReference = useRef<PlayerState | null>(null);

  // Методы стора для управления громкостью
  const setVolume = usePlayerStore(state => state.setVolume);

  const flushVolumeQueue = useCallback(() => {
    if (volumeSendInFlightReference.current) {
      return;
    }

    if (!connectionReference.current) {
      return;
    }

    volumeSendInFlightReference.current = true;
    void (async () => {
      try {
        while (desiredVolumeReference.current !== null) {
          const target = desiredVolumeReference.current;
          const connection = connectionReference.current;
          if (!connection) {
            break;
          }

          desiredVolumeReference.current = null;
          try {
            const result = await connection.send<VolumeUpdateResult>(
              "SetVolume",
              target
            );

            if (result && Number.isFinite(result.volumeRevision)) {
              minAcceptedVolumeRevisionReference.current = Math.max(
                minAcceptedVolumeRevisionReference.current,
                result.volumeRevision
              );

              if (
                isMountedReference.current &&
                desiredVolumeReference.current === null &&
                Number.isFinite(result.volume) &&
                usePlayerStore.getState().volume !== result.volume
              ) {
                usePlayerStore.getState().setVolume(result.volume);
              }
            }
          } catch (error) {
            console.error(
              "[useSoundRequestPlayer] Ошибка при отправке громкости:",
              error
            );
            desiredVolumeReference.current = null;
            showToast({
              success: false,
              message: "Ошибка при обновлении громкости",
            });
            break;
          }
        }
      } finally {
        volumeSendInFlightReference.current = false;
      }
    })();
  }, [showToast]);

  // Подключение к хабу очереди звуковых запросов.
  //
  // Обработчики забираются вместе с владением соединением, а не передаются в
  // `start`. У адаптера есть `on`, и он возвращает отписку, — утверждение
  // «отписки у адаптера нет» было неверным, и из-за него подписка оставалась в
  // карте соединения навсегда: обработчик размонтированного пульта продолжал
  // писать в стор при живом на вид экране.
  useEffect(() => {
    isMountedReference.current = true;

    const onPlayerStateChange = (state: PlayerState) => {
      const incomingVolume = state.volume;
      const incomingFinite =
        typeof incomingVolume === "number" && Number.isFinite(incomingVolume);
      const incomingRevision =
        typeof state.volumeRevision === "number" ? state.volumeRevision : 0;
      const localVolume = usePlayerStore.getState().volume;
      const localPending =
        desiredVolumeReference.current !== null ||
        volumeSendInFlightReference.current;
      const stale =
        incomingRevision < minAcceptedVolumeRevisionReference.current;
      const acceptServerVolume = incomingFinite && !localPending && !stale;
      const resolvedVolume = acceptServerVolume ? incomingVolume : localVolume;
      const appliedState =
        resolvedVolume === state.volume
          ? state
          : { ...state, volume: resolvedVolume };

      if (acceptServerVolume) {
        minAcceptedVolumeRevisionReference.current = Math.max(
          minAcceptedVolumeRevisionReference.current,
          incomingRevision
        );
        if (localVolume !== resolvedVolume) {
          setVolume(resolvedVolume);
        }
      }

      // Остальные поля применяются всегда; при локальной правке громкости
      // сохраняем последнее выбранное пользователем значение.
      playerStateReference.current = appliedState;
      setPlayerState(appliedState);
      usePlayerStore.getState().setPlayerState(appliedState);
    };

    const onQueueChanged = (payload: unknown) => {
      // Событие едет конвертом `{ queue: [...] }`, а не массивом: у сообщения
      // QueueState единственное поле `repeated queue`. Раньше объект клался в
      // стор как список, длина была undefined, и очередь не обновлялась.
      const queueItems = readQueueItems(payload);

      if (queueItems !== null) {
        setQueue(queueItems);
        // Синхронизируем с store
        usePlayerStore.getState().setQueue(queueItems);
      }
    };

    // Владение соединением: сокет на хаб один на документ, а потребителей два —
    // пульт и видеоэкран. Отпускаем владение вместе с подпиской, а не закрываем
    // соединение, иначе размонтирование одного закрыло бы канал у другого.
    const release = soundRequestConnection.acquire({
      PlayerStateChange: onPlayerStateChange as (payload: never) => void,
      QueueChanged: onQueueChanged as (payload: never) => void,
    });

    void soundRequestConnection
      .start()
      .then(adapter => {
        if (!isMountedReference.current) {
          return;
        }
        connectionReference.current = adapter;
        if (desiredVolumeReference.current !== null) {
          flushVolumeQueue();
        }
      })
      .catch((error: unknown) => {
        console.error(
          "[useSoundRequestPlayer] Ошибка подключения к хабу очереди:",
          error
        );
      });

    return () => {
      isMountedReference.current = false;
      connectionReference.current = null;
      desiredVolumeReference.current = null;
      release();
    };
  }, [flushVolumeQueue]);

  // Перезапрашиваем очередь/историю только при смене текущего трека, а не на
  // каждом progress/volume-обновлении состояния.
  const queueRefreshKey = playerState
    ? `${playerState.currentQueueItemId ?? playerState.currentQueueItem?.id ?? ""}:${playerState.currentQueueItem?.track?.id ?? ""}`
    : null;

  useEffect(() => {
    if (!queueRefreshKey) return;

    const updateData = async () => {
      try {
        const queueResponse = await soundRequestApi.soundRequestQueueList();
        const historyResponse =
          await soundRequestApi.soundRequestHistoryQueueItemsList({
            count: 5,
          });

        if (queueResponse.data.success && queueResponse.data.data) {
          setQueue(queueResponse.data.data);
          // Синхронизируем с store
          usePlayerStore.getState().setQueue(queueResponse.data.data);
        }

        if (historyResponse.data.success && historyResponse.data.data) {
          setHistory(historyResponse.data.data);
          // Синхронизируем с store
          usePlayerStore.getState().setHistory(historyResponse.data.data);
        }
      } catch (error) {
        console.error(
          "[useSoundRequestPlayer] Ошибка при обновлении данных:",
          error
        );
      }
    };

    void updateData();
  }, [queueRefreshKey, soundRequestApi]);

  // Загрузка состояния плеера
  const fetchPlayerState = useCallback(async () => {
    try {
      console.log("[useSoundRequestPlayer] Запрос состояния плеера...");
      const response = await soundRequestApi.soundRequestStateList();
      console.log("[useSoundRequestPlayer] Ответ от API:", {
        success: response.data.success,
        hasData: !!response.data.data,
        currentTrack: response.data.data?.currentQueueItem?.track?.trackName,
        state: response.data.data?.state,
      });

      if (!response.data.success) {
        console.error(
          "[useSoundRequestPlayer] API вернул success=false:",
          response.data
        );
        return;
      }

      if (!response.data.data) {
        console.warn(
          "[useSoundRequestPlayer] API не вернул данные (data пусто)"
        );
        return;
      }

      const snapshot = response.data.data;
      const snapshotRevision =
        typeof snapshot.volumeRevision === "number"
          ? snapshot.volumeRevision
          : 0;
      minAcceptedVolumeRevisionReference.current = Math.max(
        minAcceptedVolumeRevisionReference.current,
        snapshotRevision
      );
      const localPending =
        desiredVolumeReference.current !== null ||
        volumeSendInFlightReference.current;
      const localVolume = usePlayerStore.getState().volume;
      const snapshotVolume =
        typeof snapshot.volume === "number" && Number.isFinite(snapshot.volume)
          ? snapshot.volume
          : localVolume;
      const resolvedVolume = localPending ? localVolume : snapshotVolume;
      const appliedState =
        resolvedVolume === snapshot.volume
          ? snapshot
          : { ...snapshot, volume: resolvedVolume };
      playerStateReference.current = appliedState;
      setPlayerState(appliedState);
      if (!localPending && Number.isFinite(snapshot.volume)) {
        setVolume(snapshot.volume);
      }
      usePlayerStore.getState().setPlayerState(appliedState);
      console.log("[useSoundRequestPlayer] Состояние плеера обновлено");
    } catch (error) {
      console.error(
        "[useSoundRequestPlayer] Ошибка загрузки состояния плеера:",
        error
      );
    }
  }, [soundRequestApi]);

  // Загрузка очереди
  const fetchQueue = useCallback(async () => {
    try {
      console.log("[useSoundRequestPlayer] Запрос очереди...");
      const response = await soundRequestApi.soundRequestQueueList();
      console.log("[useSoundRequestPlayer] Очередь получена:", {
        success: response.data.success,
        count: response.data.data?.length || 0,
      });

      if (!response.data.success) {
        console.error(
          "[useSoundRequestPlayer] API очереди вернул success=false:",
          response.data
        );
        return;
      }

      if (response.data.data) {
        setQueue(response.data.data);
        // Синхронизируем с store
        usePlayerStore.getState().setQueue(response.data.data);
      }
    } catch (error) {
      console.error("[useSoundRequestPlayer] Ошибка загрузки очереди:", error);
    }
  }, [soundRequestApi]);

  // Загрузка истории
  const fetchHistory = useCallback(
    async (count: number = 20) => {
      try {
        console.log("[useSoundRequestPlayer] Запрос истории...");
        const response =
          await soundRequestApi.soundRequestHistoryQueueItemsList({
            count,
          });
        console.log("[useSoundRequestPlayer] История получена:", {
          success: response.data.success,
          count: response.data.data?.length || 0,
        });

        if (!response.data.success) {
          console.error(
            "[useSoundRequestPlayer] API истории вернул success=false:",
            response.data
          );
          return;
        }

        if (response.data.data) {
          setHistory(response.data.data);
          // Синхронизируем с store
          usePlayerStore.getState().setHistory(response.data.data);
        }
      } catch (error) {
        console.error(
          "[useSoundRequestPlayer] Ошибка загрузки истории плеера:",
          error
        );
      }
    },
    [soundRequestApi]
  );

  // Обновление очереди при переключении треков теперь происходит автоматически
  // через useEffect отслеживания изменений playerState (см. выше)

  // Инициализация
  useEffect(() => {
    console.log(
      "[useSoundRequestPlayer] Инициализация - загружаем начальные данные"
    );
    // Загружаем начальное состояние (если SignalR еще не отправил)
    // Очередь и история (последние 5 треков) будут автоматически загружены
    // при получении playerState через SignalR
    fetchPlayerState();
  }, [fetchPlayerState]);

  // Вспомогательная функция для отправки изменений состояния через SignalR
  const updatePlayerState = useCallback(
    async (updates: Partial<PlayerState>) => {
      if (!connectionReference.current || !playerStateReference.current) {
        console.warn("[useSoundRequestPlayer] Нет подключения или состояния");
        return;
      }

      try {
        const newState: PlayerState = {
          ...playerStateReference.current,
          ...updates,
        };
        if (!("volume" in updates)) {
          const localVolume = usePlayerStore.getState().volume;
          if (Number.isFinite(localVolume)) {
            newState.volume = localVolume;
          }
        }

        console.log(
          "[useSoundRequestPlayer] Отправка FrontStateChange:",
          newState
        );
        await connectionReference.current.send("FrontStateChange", newState);
      } catch (error) {
        console.error(
          "[useSoundRequestPlayer] Ошибка при отправке FrontStateChange:",
          error
        );
        showToast({
          success: false,
          message: "Ошибка при обновлении состояния плеера",
        });
      }
    },
    [showToast]
  );

  // Управление воспроизведением
  const handlePlay = useCallback(async () => {
    usePlayerStore.getState().setLoading(true);
    await updatePlayerState({ state: PlayerStateStateEnum.Playing });
    usePlayerStore.getState().setLoading(false);
  }, [updatePlayerState]);

  const handlePause = useCallback(async () => {
    usePlayerStore.getState().setLoading(true);
    await updatePlayerState({ state: PlayerStateStateEnum.Paused });
    usePlayerStore.getState().setLoading(false);
  }, [updatePlayerState]);

  const handleTogglePlayPause = useCallback(async () => {
    usePlayerStore.getState().setLoading(true);
    const newState =
      playerStateReference.current?.state === PlayerStateStateEnum.Playing
        ? PlayerStateStateEnum.Paused
        : PlayerStateStateEnum.Playing;
    await updatePlayerState({ state: newState });
    usePlayerStore.getState().setLoading(false);
  }, [updatePlayerState]);

  const handleStop = useCallback(async () => {
    usePlayerStore.getState().setLoading(true);
    await updatePlayerState({ state: PlayerStateStateEnum.Stopped });
    usePlayerStore.getState().setLoading(false);
  }, [updatePlayerState]);

  // Управление переключением треков через SignalR
  const handleSkip = useCallback(async () => {
    if (!connectionReference.current) {
      console.warn("[useSoundRequestPlayer] Нет подключения к SignalR");
      showToast({
        success: false,
        message: "Нет подключения к серверу",
      });
      return;
    }

    try {
      usePlayerStore.getState().setLoading(true);
      console.log("[useSoundRequestPlayer] Отправка SkipTrack");
      await connectionReference.current.send("SkipTrack");

      // Обновляем очередь и историю после переключения
      console.log(
        "[useSoundRequestPlayer] Обновление очереди и истории после Skip"
      );
      await Promise.all([fetchQueue(), fetchHistory(5)]);
    } catch (error) {
      console.error(
        "[useSoundRequestPlayer] Ошибка при пропуске трека:",
        error
      );
    } finally {
      usePlayerStore.getState().setLoading(false);
    }
  }, [showToast, fetchQueue, fetchHistory]);

  const handlePlayNext = useCallback(async () => {
    // Псевдоним для handleSkip
    await handleSkip();
  }, [handleSkip]);

  const handlePlayPrevious = useCallback(async () => {
    if (!connectionReference.current) {
      console.warn("[useSoundRequestPlayer] Нет подключения к SignalR");
      showToast({
        success: false,
        message: "Нет подключения к серверу",
      });
      return;
    }

    try {
      usePlayerStore.getState().setLoading(true);
      console.log("[useSoundRequestPlayer] Отправка PlayPrevious");
      await connectionReference.current.send("PlayPrevious");

      // Обновляем очередь и историю после переключения
      console.log(
        "[useSoundRequestPlayer] Обновление очереди и истории после PlayPrevious"
      );
      await Promise.all([fetchQueue(), fetchHistory(5)]);
    } catch (error) {
      console.error(
        "[useSoundRequestPlayer] Ошибка при переключении на предыдущий трек:",
        error
      );
      showToast({
        success: false,
        message: "Ошибка при переключении на предыдущий трек",
      });
    } finally {
      usePlayerStore.getState().setLoading(false);
    }
  }, [showToast, fetchQueue, fetchHistory]);

  // Управление громкостью с debounce и игнорированием обновлений от бэкенда
  const handleSeek = useCallback(async (seconds: number) => {
    if (!connectionReference.current) {
      return;
    }

    const duration = parseDurationToSeconds(
      playerStateReference.current?.currentQueueItem?.track?.duration
    );
    const bounded =
      duration > 0
        ? Math.min(Math.max(seconds, 0), duration)
        : Math.max(seconds, 0);

    try {
      await connectionReference.current.send("SeekTrack", bounded);
    } catch (error) {
      console.error("[useSoundRequestPlayer] Seek failed:", error);
    }
  }, []);

  const handleVolumeChange = useCallback(
    (newVolume: number) => {
      if (!Number.isFinite(newVolume)) {
        return;
      }

      const normalized = Math.min(Math.max(newVolume, 0), 100);
      if (desiredVolumeReference.current === normalized) {
        return;
      }
      const currentLocalVolume = usePlayerStore.getState().volume;
      if (
        currentLocalVolume === normalized &&
        desiredVolumeReference.current === null &&
        !volumeSendInFlightReference.current
      ) {
        return;
      }

      // UI и звук панели обновляются сразу; отправка идёт через latest-value
      // mailbox: в полёте один SetVolume, промежуточные значения схлопываются.
      if (currentLocalVolume !== normalized) {
        usePlayerStore.getState().setVolume(normalized);
      }
      desiredVolumeReference.current = normalized;
      flushVolumeQueue();
    },
    [flushVolumeQueue]
  );

  const handleMute = useCallback(async () => {
    const isMuted = playerStateReference.current?.isMuted ?? false;
    await updatePlayerState({ isMuted: !isMuted });
  }, [updatePlayerState]);

  // Переключение режима отображения видео
  const handleToggleVideoState = useCallback(async () => {
    const currentVideoState =
      playerStateReference.current?.videoState ??
      PlayerStateVideoStateEnum.Video;

    // Циклическое переключение: Video -> NoVideo -> AudioOnly -> Video
    const nextVideoState =
      currentVideoState === PlayerStateVideoStateEnum.Video
        ? PlayerStateVideoStateEnum.NoVideo
        : currentVideoState === PlayerStateVideoStateEnum.NoVideo
          ? PlayerStateVideoStateEnum.AudioOnly
          : PlayerStateVideoStateEnum.Video;

    await updatePlayerState({ videoState: nextVideoState });
  }, [updatePlayerState]);

  // Прямая установка режима: сегментированный переключатель не должен
  // зависеть от текущего положения цикла.
  const handleSetVideoState = useCallback(
    async (next: PlayerStateVideoStateEnum) => {
      if (playerStateReference.current?.videoState === next) {
        return;
      }

      await updatePlayerState({ videoState: next });
    },
    [updatePlayerState]
  );

  // Ближайшие 5 заказов (только для Mobile версии - не создаем для Classic)
  // Убрано из возвращаемых значений, чтобы не вызывать ререндеры Classic-компонентов
  // Mobile компонент рендерит напрямую: queue.map((item, index) => index < 5 ? ... : null)

  // Набор отображаемых видео для карусели: текущее, первые в очереди
  const displayedVideos: BaseTrackInfo[] = useMemo(() => {
    const list: BaseTrackInfo[] = [];
    if (playerState?.currentQueueItem?.track)
      list.push(playerState.currentQueueItem.track);
    for (const item of queue) {
      if (list.length >= 6) break;
      if (item.track) {
        list.push(item.track);
      }
    }
    return list;
  }, [playerState, queue]);

  // Регистрируем actions в store - используем ref для актуальных функций
  const actionsReference = useRef({
    handlePlayPrevious,
    handleTogglePlayPause,
    handleStop,
    handleSkip,
    handleMute,
    handleVolumeChange,
    handleToggleVideoState,
    handleSetVideoState,
    handleSeek,
  });

  // Обновляем ref при изменении функций
  actionsReference.current = {
    handlePlayPrevious,
    handleTogglePlayPause,
    handleStop,
    handleSkip,
    handleMute,
    handleVolumeChange,
    handleToggleVideoState,
    handleSetVideoState,
    handleSeek,
  };

  // Регистрируем actions только один раз при монтировании
  useEffect(() => {
    // Создаем proxy объект, который всегда вызывает актуальные функции из ref
    const actionsProxy = {
      handlePlayPrevious: () => actionsReference.current.handlePlayPrevious(),
      handleTogglePlayPause: () =>
        actionsReference.current.handleTogglePlayPause(),
      handleStop: () => actionsReference.current.handleStop(),
      handleSkip: () => actionsReference.current.handleSkip(),
      handleMute: () => actionsReference.current.handleMute(),
      handleVolumeChange: (volume: number) =>
        actionsReference.current.handleVolumeChange(volume),
      handleToggleVideoState: () =>
        actionsReference.current.handleToggleVideoState(),
      handleSetVideoState: (next: PlayerStateVideoStateEnum) =>
        actionsReference.current.handleSetVideoState(next),
      handleSeek: (seconds: number) =>
        actionsReference.current.handleSeek(seconds),
    };

    usePlayerStore.getState().registerActions(actionsProxy);
  }, []); // Регистрируем только один раз!

  return {
    // Состояние (только то, что используется напрямую)
    // playerState - НЕ возвращаем, т.к. он доступен через store
    // isPlaying, isStopped - НЕ возвращаем, т.к. вычисляются в компонентах
    // nextFiveOrders - НЕ возвращаем, т.к. вызывает ререндеры (Mobile может создать локально)
    queue, // Для синхронизации с store
    history, // Для синхронизации с store
    displayedVideos, // Используется для карусели

    // Обработчики управления воспроизведением (стабильные через useCallback)
    handlePlay,
    handlePause,
    handleTogglePlayPause,
    handleStop,
    handleSkip,
    handlePlayNext,
    handlePlayPrevious,

    // Обработчики управления громкостью (стабильные через useCallback)
    handleVolumeChange,
    handleMute,

    // Обработчики управления очередью (стабильные через useCallback)
    fetchQueue,

    // Обработчики управления отображением (стабильные через useCallback)
    handleToggleVideoState,
    handleSetVideoState,
    handleSeek,
  };
};
