import type { CSSProperties, ReactElement, RefObject } from "react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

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

export interface UseReactCustomPlayerParams {
  track: NonNullable<QueueItem["track"]>;
  queueItemId?: string;
  playerState: PlayerState;
  isMainPlayer: boolean;
  hasUserInteracted: boolean;
  localVolume: number;
  playerView: {
    width: string | number;
    height: string | number;
    style?: CSSProperties;
    /** По умолчанию contain; cover растягивает кадр на оставшееся место без полос. */
    objectFit?: CSSProperties["objectFit"];
  };
}

interface UseReactCustomPlayerResult {
  playerContainerRef: RefObject<HTMLDivElement>;
  playerElement: ReactElement | null;
  playbackInfo: {
    isTrackPlaying: boolean;
    isWaitingForCache: boolean;
    waitingLabel: string;
    maxTrackTimeSeconds: number;
  };
}

interface PlayerLiveState {
  isPlaying: boolean;
  isMainPlayer: boolean;
  isMutedByState: boolean;
  fallbackMuted: boolean;
  playerKey: string;
}

const isAutoplayBlocked = (error: unknown): boolean => {
  if (typeof error !== "object" || error === null) {
    return false;
  }

  return (error as { name?: string }).name === "NotAllowedError";
};

export function useReactCustomPlayer({
  track,
  queueItemId,
  playerState,
  isMainPlayer,
  localVolume,
  playerView,
}: UseReactCustomPlayerParams): UseReactCustomPlayerResult {
  const playerKey = buildPlayerKey(queueItemId, track);
  const sourceUrl = resolvePlayerSource(track);
  const isCachePending = isWaitingForCache(track);
  const waitingLabel = getPlayerWaitingLabel(track.cacheStatus);
  const isTrackPlaying =
    !isCachePending && playerState.state === PlayerStateStateEnum.Playing;

  const [fallbackMuteState, setFallbackMuteState] = useState<{
    key: string;
    value: boolean;
  }>({ key: playerKey, value: false });
  const fallbackMuted =
    fallbackMuteState.key === playerKey && fallbackMuteState.value;
  const shouldMute = !isMainPlayer || playerState.isMuted || fallbackMuted;

  const playerReference = useRef<HTMLVideoElement>(null);
  const playerContainerReference = useRef<HTMLDivElement>(null);
  const mediaTrackingCleanupReference = useRef<(() => void) | null>(null);
  const lastTrackKeyReference = useRef<string | null>(null);
  const lastSeekRevisionReference = useRef<number>(0);
  const pendingSeekReference = useRef<number | null>(null);
  const hasEndedReference = useRef<boolean>(false);
  const hasStartedReference = useRef<boolean>(false);
  const wasPlayingReference = useRef<boolean>(false);
  const trackReference = useRef(track);
  useEffect(() => {
    trackReference.current = track;
  }, [track]);

  const maxTrackTimeSeconds = useMemo(
    () => parseDurationToSeconds(track.duration),
    [track.duration]
  );

  const liveStateReference = useRef<PlayerLiveState>({
    isPlaying: isTrackPlaying,
    isMainPlayer,
    isMutedByState: playerState.isMuted,
    fallbackMuted,
    playerKey,
  });

  // Обновляем до эффектов воспроизведения/перемотки, объявленных ниже.
  useEffect(() => {
    liveStateReference.current = {
      isPlaying: isTrackPlaying,
      isMainPlayer,
      isMutedByState: playerState.isMuted,
      fallbackMuted,
      playerKey,
    };
  }, [
    fallbackMuted,
    isMainPlayer,
    isTrackPlaying,
    playerKey,
    playerState.isMuted,
  ]);

  // Всегда <video>, а не <audio>: Chrome разрешает muted-автоплей только
  // video-элементу, даже если источник — аудиофайл.
  const resolveMediaElement = useCallback((): HTMLMediaElement | null => {
    return playerReference.current;
  }, []);

  const ensurePlayback = useCallback(() => {
    const mediaElement = resolveMediaElement();
    if (!mediaElement) {
      return;
    }

    const live = liveStateReference.current;
    if (!live.isPlaying) {
      mediaElement.pause();
      return;
    }

    if (hasEndedReference.current || mediaElement.ended) {
      return;
    }

    const handlePlayFailure = (error: unknown) => {
      if (!liveStateReference.current.isPlaying) {
        return;
      }

      if (
        isAutoplayBlocked(error) &&
        !mediaElement.muted &&
        liveStateReference.current.isMainPlayer &&
        !liveStateReference.current.fallbackMuted
      ) {
        mediaElement.muted = true;
        setFallbackMuteState({
          key: liveStateReference.current.playerKey,
          value: true,
        });
        void retryPlayMuted(mediaElement);
      }
    };

    const retryPlayMuted = (target: HTMLMediaElement) => {
      try {
        const promise = target.play();
        if (promise && typeof promise.catch === "function") {
          promise.catch(() => {
            // Браузер может отклонить и muted-play; повторим на жесте/готовности.
          });
        }
      } catch {
        // Синхронный отказ оставляем до следующего события готовности/жеста.
      }
    };

    try {
      const promise = mediaElement.play();
      if (promise && typeof promise.catch === "function") {
        promise.catch(error => {
          if (resolveMediaElement() === mediaElement) {
            handlePlayFailure(error);
          }
        });
      }
    } catch (error) {
      handlePlayFailure(error);
    }
  }, [resolveMediaElement]);

  const enforcePlaybackState = useCallback(() => {
    const mediaElement = resolveMediaElement();
    if (!mediaElement) {
      return;
    }

    if (!liveStateReference.current.isPlaying) {
      mediaElement.pause();
      return;
    }

    ensurePlayback();
  }, [ensurePlayback, resolveMediaElement]);

  const applyPendingSeek = useCallback(() => {
    const targetSeconds = pendingSeekReference.current;
    if (targetSeconds === null) {
      return;
    }

    const mediaElement = resolveMediaElement();
    if (!mediaElement) {
      return;
    }

    const maximumSeconds =
      Number.isFinite(mediaElement.duration) && mediaElement.duration > 0
        ? mediaElement.duration
        : maxTrackTimeSeconds;
    const clamped =
      maximumSeconds > 0
        ? Math.min(Math.max(targetSeconds, 0), maximumSeconds)
        : Math.max(targetSeconds, 0);

    try {
      if (Math.abs(mediaElement.currentTime - clamped) > 0.05) {
        mediaElement.currentTime = clamped;
      }
      pendingSeekReference.current = null;
      hasEndedReference.current = false;
    } catch (error) {
      // Метаданные ещё не готовы: повторим на loadedmetadata/canplay.
      console.warn("[SoundRequest] Не удалось применить перемотку:", error);
      return;
    }

    if (liveStateReference.current.isPlaying) {
      ensurePlayback();
    }
  }, [ensurePlayback, maxTrackTimeSeconds, resolveMediaElement]);

  const setupMediaTracking = useCallback(() => {
    mediaTrackingCleanupReference.current?.();
    mediaTrackingCleanupReference.current = null;

    const mediaElement = resolveMediaElement();
    if (!mediaElement) {
      return;
    }

    const handleTimeUpdate = () => {
      if (!liveStateReference.current.isMainPlayer) {
        return;
      }

      const seconds = mediaElement.currentTime;
      if (!Number.isFinite(seconds) || seconds < 0) {
        return;
      }

      void useStreamOverlayStore.getState().reportProgress(seconds);
    };
    const handleLoadedMetadata = () => {
      applyPendingSeek();
      enforcePlaybackState();
    };
    const handleCanPlay = () => {
      if (liveStateReference.current.isPlaying) {
        ensurePlayback();
      }
    };

    mediaElement.addEventListener("timeupdate", handleTimeUpdate);
    mediaElement.addEventListener("loadedmetadata", handleLoadedMetadata);
    mediaElement.addEventListener("canplay", handleCanPlay);

    mediaTrackingCleanupReference.current = () => {
      mediaElement.removeEventListener("timeupdate", handleTimeUpdate);
      mediaElement.removeEventListener("loadedmetadata", handleLoadedMetadata);
      mediaElement.removeEventListener("canplay", handleCanPlay);
    };
  }, [
    applyPendingSeek,
    enforcePlaybackState,
    ensurePlayback,
    resolveMediaElement,
  ]);

  // Получатель времени — фактическое время media-элемента этого экрана.
  useEffect(() => {
    useStreamOverlayStore.getState().registerTimeGetter(() => {
      const player = resolveMediaElement();
      if (player && typeof player.currentTime === "number") {
        return player.currentTime;
      }
      return 0;
    });

    return () => {
      useStreamOverlayStore.getState().registerTimeGetter(null);
    };
  }, [resolveMediaElement]);

  useEffect(
    () => () => {
      mediaTrackingCleanupReference.current?.();
      mediaTrackingCleanupReference.current = null;
    },
    []
  );

  // Начальная позиция и явная перемотка: только здесь меняется currentTime.
  useEffect(() => {
    const stateRevision = playerState.seekRevision ?? 0;
    const confirmedSeconds = parseDurationToSeconds(
      playerState.currentTrackProgress
    );

    if (lastTrackKeyReference.current !== playerKey) {
      lastTrackKeyReference.current = playerKey;
      lastSeekRevisionReference.current = stateRevision;
      pendingSeekReference.current = confirmedSeconds;
      hasEndedReference.current = false;
      hasStartedReference.current = false;
      applyPendingSeek();
      return;
    }

    if (lastSeekRevisionReference.current !== stateRevision) {
      lastSeekRevisionReference.current = stateRevision;
      pendingSeekReference.current = confirmedSeconds;
      applyPendingSeek();
    }
  }, [
    applyPendingSeek,
    playerKey,
    playerState.currentTrackProgress,
    playerState.seekRevision,
  ]);

  // Подписка на DOM-media после монтирования/смены источника.
  useEffect(() => {
    setupMediaTracking();
  }, [playerKey, setupMediaTracking, sourceUrl]);

  // State — единственный источник play/pause: Playing запускает, остальное ставит паузу.
  useEffect(() => {
    enforcePlaybackState();
  }, [enforcePlaybackState, isTrackPlaying, playerKey, sourceUrl]);

  // Пауза от сервера: отдаём точную позицию остановки, не перематывая media.
  useEffect(() => {
    const wasPlaying = wasPlayingReference.current;
    wasPlayingReference.current = isTrackPlaying;

    if (wasPlaying && !isTrackPlaying && isMainPlayer) {
      const mediaElement = resolveMediaElement();
      if (
        mediaElement &&
        Number.isFinite(mediaElement.currentTime) &&
        mediaElement.currentTime >= 0
      ) {
        void useStreamOverlayStore
          .getState()
          .reportProgress(mediaElement.currentTime);
      }
    }
  }, [isMainPlayer, isTrackPlaying, resolveMediaElement]);

  // После первого жеста браузера возвращаем звук, если state не требует mute.
  useEffect(() => {
    if (!fallbackMuted) {
      return;
    }

    const restoreSound = () => {
      setFallbackMuteState({ key: playerKey, value: false });
      liveStateReference.current = {
        ...liveStateReference.current,
        fallbackMuted: false,
      };
      const mediaElement = resolveMediaElement();

      if (
        mediaElement &&
        liveStateReference.current.isMainPlayer &&
        !liveStateReference.current.isMutedByState
      ) {
        mediaElement.muted = false;
      }

      ensurePlayback();
    };

    document.addEventListener("pointerdown", restoreSound, { once: true });
    document.addEventListener("keydown", restoreSound, { once: true });

    return () => {
      document.removeEventListener("pointerdown", restoreSound);
      document.removeEventListener("keydown", restoreSound);
    };
  }, [ensurePlayback, fallbackMuted, playerKey, resolveMediaElement]);

  const handleEnded = useCallback(() => {
    hasEndedReference.current = true;
    if (liveStateReference.current.isMainPlayer) {
      void useStreamOverlayStore.getState().notifyEnded(trackReference.current);
    }
  }, []);

  const handleError = useCallback(() => {
    if (liveStateReference.current.isMainPlayer) {
      void useStreamOverlayStore.getState().notifyError(trackReference.current);
    }
  }, []);

  const handlePause = useCallback(() => {
    const mediaElement = resolveMediaElement();
    if (
      !liveStateReference.current.isPlaying ||
      hasEndedReference.current ||
      mediaElement?.ended
    ) {
      return;
    }

    // Внутренняя пауза (буфер, фоновая вкладка) не меняет state: снова играем.
    ensurePlayback();
  }, [ensurePlayback, resolveMediaElement]);

  const handlePlay = useCallback(() => {
    hasEndedReference.current = false;

    if (
      liveStateReference.current.isMainPlayer &&
      !hasStartedReference.current
    ) {
      hasStartedReference.current = true;
      void useStreamOverlayStore
        .getState()
        .notifyStarted(trackReference.current);
    }
  }, []);

  // React не применяет volume как prop к <video>, поэтому синхронизируем свойство вручную.
  useEffect(() => {
    const mediaElement = resolveMediaElement();
    if (!mediaElement) {
      return;
    }

    const normalizedVolume = Math.min(Math.max(localVolume / 100, 0), 1);
    if (
      Number.isFinite(normalizedVolume) &&
      Math.abs(mediaElement.volume - normalizedVolume) > 0.001
    ) {
      mediaElement.volume = normalizedVolume;
    }
  }, [localVolume, playerKey, resolveMediaElement, sourceUrl]);

  const playerProperties = useMemo(
    () => ({
      muted: shouldMute,
      onEnded: handleEnded,
      onError: handleError,
      onPause: handlePause,
      onPlay: handlePlay,
    }),
    [handleEnded, handleError, handlePause, handlePlay, shouldMute]
  );

  const playerElement = useMemo(
    () =>
      sourceUrl ? (
        <video
          ref={playerReference}
          key={playerKey}
          src={sourceUrl}
          {...playerProperties}
          width={playerView.width}
          height={playerView.height}
          controls={false}
          playsInline
          preload="auto"
          style={{
            width: "100%",
            height: "100%",
            objectFit: playerView.objectFit ?? "contain",
            ...playerView.style,
          }}
        />
      ) : null,
    [
      playerKey,
      playerProperties,
      playerView.height,
      playerView.objectFit,
      playerView.style,
      playerView.width,
      sourceUrl,
    ]
  );

  return {
    playerContainerRef: playerContainerReference,
    playerElement,
    playbackInfo: {
      isTrackPlaying,
      isWaitingForCache: isCachePending,
      waitingLabel,
      maxTrackTimeSeconds,
    },
  };
}
