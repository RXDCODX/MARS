import { create } from "zustand";

import { SoundRequest } from "@/shared/api";
import { PlayerStateStateEnum } from "@/shared/api";
import { defaultApiConfig } from "@/shared/api/api-config";
import type { PlayerState, QueueItem } from "@/shared/api";
import type { HubAdapter } from "@/shared/api/realtime/hubAdapter";
import { soundRequestConnection } from "@/shared/api/realtime/hubConnections";

import { parseDurationToSeconds } from "../utils/parseDuration";

interface StreamOverlayStoreState {
  playerState: PlayerState | null;
  hasUserInteracted: boolean;
  currentProgressSeconds: number;
  connection: HubAdapter | null;
  isInitialized: boolean;
  localVolume: number;
  isVolumeManuallyChanged: boolean;
  isMainPlayerContext: boolean;
  getCurrentTimeRef: (() => number) | null;

  init: (defaultHasUserInteracted: boolean) => Promise<void>;
  dispose: () => Promise<void>;
  markUserInteraction: () => void;
  reportProgress: (playedSeconds: number) => Promise<void>;
  notifyEnded: (track: QueueItem["track"]) => Promise<void>;
  notifyStarted: (track: QueueItem["track"]) => Promise<void>;
  notifyError: (track: QueueItem["track"]) => Promise<void>;
  setLocalVolume: (volume: number) => void;
  syncPlaybackState: (
    nextState: PlayerStateStateEnum.Playing | PlayerStateStateEnum.Paused
  ) => Promise<void>;
  setIsMainPlayerContext: (isMainPlayer: boolean) => void;
  registerTimeGetter: (getter: (() => number) | null) => void;
}

function extractQueueItemId(state: PlayerState | null): string | undefined {
  return state?.currentQueueItem?.id;
}

async function sendToHub(
  connection: HubAdapter | null,
  methodName: string,
  errorMessage: string,
  ...arguments_: unknown[]
): Promise<boolean> {
  if (!connection) {
    return false;
  }

  try {
    await connection.send(methodName, ...arguments_);
    return true;
  } catch (error) {
    console.error(errorMessage, error);
    return false;
  }
}

/**
 * Отписка от владения соединением с хабом очереди звуковых запросов.
 *
 * В замыкании рядом со стором, а не в состоянии: это служебная величина, а не
 * данные для отрисовки. В состоянии ей место разве что для индикации.
 */
let releaseConnection: (() => void) | null = null;

/**
 * Клиент REST для снимка состояния на старте.
 *
 * Хаб приносит только изменения, поэтому без этого запроса оверлей оставался
 * пустым, пока стример не нажмёт play/pause.
 */
const soundRequestApi = new SoundRequest(defaultApiConfig);

export const useStreamOverlayStore = create<StreamOverlayStoreState>(
  (set, get) => ({
    playerState: null,
    hasUserInteracted: false,
    currentProgressSeconds: 0,
    connection: null,
    isInitialized: false,
    localVolume: 100,
    isVolumeManuallyChanged: false,
    isMainPlayerContext: true,
    getCurrentTimeRef: null,

    init: async defaultHasUserInteracted => {
      const currentState = get();

      if (currentState.isInitialized) {
        if (defaultHasUserInteracted && !currentState.hasUserInteracted) {
          set({ hasUserInteracted: true });
        }
        return;
      }

      set({
        hasUserInteracted: defaultHasUserInteracted,
        isInitialized: true,
      });

      // Снимок состояния обязателен: хаб при подключении не присылает текущее
      // состояние, только последующие изменения. Без запроса оверлей в OBS
      // висел пустым до первого play/pause — на стриме это выглядело как
      // «оверлей не работает».
      void soundRequestApi
        .soundRequestStateList()
        .then(response => {
          const snapshot = response.data?.data;

          if (!snapshot || get().playerState !== null) {
            return;
          }

          const state = get();

          set({
            playerState: snapshot,
            currentProgressSeconds: parseDurationToSeconds(
              snapshot.currentTrackProgress
            ),
            localVolume: state.isVolumeManuallyChanged
              ? state.localVolume
              : snapshot.volume,
          });
        })
        .catch(error => {
          console.error(
            "[StreamOverlayStore] Не удалось загрузить состояние плеера",
            error
          );
        });

      // Обработчик забирается вместе с владением соединением. У адаптера есть on, и
      // он возвращает отписку, — утверждение «отписки у адаптера нет» было
      // неверным, и из-за него подписка оставалась в карте соединения навсегда.
      const onPlayerStateChange = (playerState: PlayerState) => {
        const state = get();
        const previousPlayerState = state.playerState;
        const newProgressSeconds = parseDurationToSeconds(
          playerState.currentTrackProgress
        );
        const currentQueueItemId = extractQueueItemId(playerState);
        const previousQueueItemId = extractQueueItemId(previousPlayerState);
        const isNewTrack =
          currentQueueItemId && currentQueueItemId !== previousQueueItemId;
        const shouldResetProgress = isNewTrack || !previousPlayerState;
        // Смена серверной громкости (ползунок на треклисте) важнее локальной
        // правки громкости в самом оверлее; событие с той же громкостью
        // (прогресс, смена трека) локальную правку не затирает.
        const serverVolumeChanged =
          !previousPlayerState ||
          previousPlayerState.volume !== playerState.volume;
        const preserveLocalVolume =
          !serverVolumeChanged && state.isVolumeManuallyChanged;

        set({
          playerState,
          currentProgressSeconds:
            (shouldResetProgress && newProgressSeconds >= 0) ||
            newProgressSeconds > 0
              ? newProgressSeconds
              : state.currentProgressSeconds,
          localVolume: preserveLocalVolume
            ? state.localVolume
            : playerState.volume,
          isVolumeManuallyChanged: preserveLocalVolume
            ? state.isVolumeManuallyChanged
            : false,
        });
      };

      try {
        // Забираем владение соединением до старта: сокет на хаб один на
        // документ, а потребителей два. Владение и подписка отпускаются в dispose,
        // и соединение закрывается только когда не осталось никого.
        releaseConnection = soundRequestConnection.acquire({
          PlayerStateChange: onPlayerStateChange as (payload: never) => void,
        });

        const connection = await soundRequestConnection.start();
        set({ connection });
      } catch (error) {
        console.error(
          "[StreamOverlayStore] Не удалось подключиться к хабу очереди",
          error
        );
      }
    },

    dispose: async () => {
      // Соединение на хаб очереди звуковых запросов одно на документ, а
      // потребителей два: пульт и видеоэкран. Раньше здесь стоял `stop()`, и
      // размонтирование видеоэкрана закрывало канал у пульта: SkipTrack и
      // FrontStateChange откатывались с «connection is disconnected», а
      // PlayerStateChange переставали приходить — при живом на вид плеере.
      releaseConnection?.();
      releaseConnection = null;

      set({
        playerState: null,
        hasUserInteracted: false,
        currentProgressSeconds: 0,
        connection: null,
        isInitialized: false,
        localVolume: 100,
        isVolumeManuallyChanged: false,
      });
    },

    markUserInteraction: () => {
      set({ hasUserInteracted: true });
    },

    reportProgress: async playedSeconds => {
      const { connection } = get();

      if (playedSeconds < 0) {
        return;
      }

      set({ currentProgressSeconds: playedSeconds });

      const progressSeconds = Math.max(0, Math.floor(playedSeconds));
      await sendToHub(
        connection,
        "TrackProgress",
        "[StreamOverlayStore] Не удалось отправить прогресс трека",
        progressSeconds
      );
    },

    notifyEnded: async track => {
      const { connection } = get();

      if (!track || !connection) {
        return;
      }

      await sendToHub(
        connection,
        "Ended",
        "[StreamOverlayStore] Не удалось отправить событие завершения трека",
        track
      );
    },

    notifyStarted: async track => {
      const { connection } = get();

      if (!track || !connection) {
        return;
      }

      await sendToHub(
        connection,
        "Started",
        "[StreamOverlayStore] Не удалось отправить событие старта трека",
        track
      );
    },

    notifyError: async track => {
      const { connection } = get();

      if (!track || !connection) {
        return;
      }

      await sendToHub(
        connection,
        "ErrorPlaying",
        "[StreamOverlayStore] Не удалось отправить событие ошибки воспроизведения",
        track
      );
    },

    setLocalVolume: volume => {
      if (volume < 0 || volume > 100) {
        return;
      }

      set({
        localVolume: volume,
        isVolumeManuallyChanged: true,
      });
    },

    syncPlaybackState: async nextState => {
      const state = get();

      if (!state.playerState) {
        return;
      }

      if (state.playerState.state === nextState) {
        return;
      }

      const previousState = state.playerState;

      set({
        playerState: {
          ...previousState,
          state: nextState,
        },
      });

      const newState: PlayerState = {
        ...previousState,
        state: nextState,
      };

      const isSynced = await sendToHub(
        state.connection,
        "FrontStateChange",
        "[StreamOverlayStore] Не удалось синхронизировать play/pause состояние",
        newState
      );

      if (!isSynced && state.connection) {
        set({ playerState: previousState });
      }
    },

    setIsMainPlayerContext: isMainPlayer => {
      set({ isMainPlayerContext: isMainPlayer });
    },
    registerTimeGetter: getter => {
      set({ getCurrentTimeRef: getter });
    },
  })
);
