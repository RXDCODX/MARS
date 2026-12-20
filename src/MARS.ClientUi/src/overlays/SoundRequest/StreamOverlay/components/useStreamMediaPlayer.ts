import type { RefCallback } from "react";
import { useCallback, useEffect, useMemo, useRef } from "react";

import type { PlayerState, QueueItem } from "@/shared/api";
import { PlayerStateStateEnum } from "@/shared/api";

import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import { parseDurationToSeconds } from "../utils/parseDuration";
import {
  buildPlayerKey,
  getPlayerWaitingLabel,
  isWaitingForCache,
  resolvePlayerSource,
} from "./playerSource";
import {
  StreamMediaPlayer,
  type StreamMediaPlayerHandlers,
  type StreamMediaPlayerView,
} from "./StreamMediaPlayer";

export interface UseStreamMediaPlayerParams {
  track: NonNullable<QueueItem["track"]>;
  queueItemId?: string;
  playerState: PlayerState;
  isMainPlayer: boolean;
  localVolume: number;
  playerView: StreamMediaPlayerView;
}

interface UseStreamMediaPlayerResult {
  playerContainerRef: RefCallback<HTMLDivElement>;
  playbackInfo: {
    isTrackPlaying: boolean;
    isWaitingForCache: boolean;
    waitingLabel: string;
    maxTrackTimeSeconds: number;
  };
}

/**
 * Тонкий React-хук над {@link StreamMediaPlayer}.
 *
 * Состояние хаба — единственный источник play/pause, а media-события только
 * сообщают о старте/конце/ошибке и отправляют прогресс. Сам `<video>` создаётся
 * один раз движком и живёт в контейнере, который передан в `playerContainerRef`.
 */
export function useStreamMediaPlayer({
  track,
  queueItemId,
  playerState,
  isMainPlayer,
  localVolume,
  playerView,
}: UseStreamMediaPlayerParams): UseStreamMediaPlayerResult {
  const playerKey = buildPlayerKey(queueItemId, track);
  const sourceUrl = resolvePlayerSource(track);
  const isCachePending = isWaitingForCache(track);
  const waitingLabel = getPlayerWaitingLabel(track.cacheStatus);
  const isTrackPlaying =
    !isCachePending && playerState.state === PlayerStateStateEnum.Playing;
  const seekRevision = playerState.seekRevision ?? 0;
  const confirmedSeconds = parseDurationToSeconds(
    playerState.currentTrackProgress
  );

  const maxTrackTimeSeconds = useMemo(
    () => parseDurationToSeconds(track.duration),
    [track.duration]
  );

  const trackReference = useRef(track);
  useEffect(() => {
    trackReference.current = track;
  }, [track]);

  const engineReference = useRef<StreamMediaPlayer | null>(null);
  const handlersReference = useRef<StreamMediaPlayerHandlers>({
    onStarted: () => {
      engineReference.current?.logDebug("store:notify-started");
      void useStreamOverlayStore
        .getState()
        .notifyStarted(trackReference.current);
    },
    onEnded: () => {
      engineReference.current?.logDebug("store:notify-ended");
      void useStreamOverlayStore.getState().notifyEnded(trackReference.current);
    },
    onError: () => {
      engineReference.current?.logDebug("store:notify-error");
      void useStreamOverlayStore.getState().notifyError(trackReference.current);
    },
    onTimeUpdate: seconds => {
      void useStreamOverlayStore.getState().reportProgress(seconds);
    },
  });

  const playerContainerRef = useCallback<RefCallback<HTMLDivElement>>(node => {
    if (!node) {
      engineReference.current?.detach();
      return;
    }

    if (!engineReference.current) {
      engineReference.current = new StreamMediaPlayer(
        handlersReference.current
      );
    }

    engineReference.current.attach(node);
  }, []);

  useEffect(() => {
    useStreamOverlayStore.getState().registerTimeGetter(() => {
      return engineReference.current?.getCurrentTime() ?? 0;
    });

    return () => {
      useStreamOverlayStore.getState().registerTimeGetter(null);
    };
  }, []);

  // Громкость из store применяется к media-элементу сразу из подписки, не
  // дожидаясь React-рендера и пассивного эффекта.
  useEffect(() => {
    return useStreamOverlayStore.subscribe((state, previousState) => {
      if (state.localVolume !== previousState.localVolume) {
        engineReference.current?.setVolume(state.localVolume);
      }
    });
  }, []);

  // Прогресс меняется часто и не должен будить синхронизацию media: читаем
  // актуальные значения из ref, а эффект запускаем только на значимых полях.
  const syncValuesReference = useRef({
    confirmedSeconds,
    maxTrackTimeSeconds,
    playerView,
  });
  syncValuesReference.current = {
    confirmedSeconds,
    maxTrackTimeSeconds,
    playerView,
  };

  useEffect(() => {
    const engine = engineReference.current;
    if (!engine) {
      return;
    }

    const syncValues = syncValuesReference.current;
    engine.sync({
      sourceKey: playerKey,
      sourceUrl,
      isPlaying: isTrackPlaying,
      isMainPlayer,
      isMuted: playerState.isMuted,
      volume: localVolume,
      seekRevision,
      confirmedSeconds: syncValues.confirmedSeconds,
      durationSeconds: syncValues.maxTrackTimeSeconds,
      view: syncValues.playerView,
    });
  }, [
    isMainPlayer,
    isTrackPlaying,
    localVolume,
    playerKey,
    playerState.isMuted,
    playerView.height,
    playerView.objectFit,
    playerView.style,
    playerView.width,
    seekRevision,
    sourceUrl,
  ]);

  return {
    playerContainerRef,
    playbackInfo: {
      isTrackPlaying,
      isWaitingForCache: isCachePending,
      waitingLabel,
      maxTrackTimeSeconds,
    },
  };
}
