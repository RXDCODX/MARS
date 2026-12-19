import type {
  CSSProperties,
  ReactElement,
  RefObject,
  SyntheticEvent,
} from "react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import ReactPlayer from "react-player";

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
  pauseSuppressionMs?: number;
  playerView: {
    width: string | number;
    height: string | number;
    controls: boolean;
    style?: CSSProperties;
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
    currentSecondProgress: number;
  };
}

export function useReactCustomPlayer({
  track,
  queueItemId,
  playerState,
  isMainPlayer,
  hasUserInteracted,
  localVolume,
  pauseSuppressionMs = 0,
  playerView,
}: UseReactCustomPlayerParams): UseReactCustomPlayerResult {
  const playerKey = buildPlayerKey(queueItemId, track);
  const sourceUrl = resolvePlayerSource(track);
  const isCachePending = isWaitingForCache(track);
  const waitingLabel = getPlayerWaitingLabel(track.cacheStatus);
  const isSignalRIsTrackPlaying =
    playerState.state === PlayerStateStateEnum.Playing;
  const [localPlaybackOverrideState, setLocalPlaybackOverrideState] = useState<{
    key: string;
    value: boolean | null;
  }>({ key: playerKey, value: null });
  const localPlaybackOverride =
    localPlaybackOverrideState.key === playerKey
      ? localPlaybackOverrideState.value
      : null;
  const effectiveLocalPlaybackOverride =
    localPlaybackOverride === isSignalRIsTrackPlaying
      ? null
      : localPlaybackOverride;

  const isTrackPlaying =
    !isCachePending &&
    (isMainPlayer && effectiveLocalPlaybackOverride !== null
      ? effectiveLocalPlaybackOverride
      : isSignalRIsTrackPlaying);

  const playerReference = useRef<HTMLVideoElement>(null);
  const playerContainerReference = useRef<HTMLDivElement>(null);
  const progressAppliedReference = useRef<boolean>(false);
  const ignorePauseUntilReference = useRef<number>(0);
  const isBufferingReference = useRef<boolean>(false);
  const volumeTrackingCleanupReference = useRef<(() => void) | null>(null);

  const shouldMute = !hasUserInteracted || playerState.isMuted;
  const maxTrackTimeSeconds = useMemo(
    () => parseDurationToSeconds(track.duration),
    [track.duration]
  );
  const [currentSecondProgress, setCurrentSecondProgress] = useState<number>(0);

  const [lastSignalRState, setLastSignalRState] = useState(
    isSignalRIsTrackPlaying
  );
  if (lastSignalRState !== isSignalRIsTrackPlaying) {
    setLastSignalRState(isSignalRIsTrackPlaying);
    setLocalPlaybackOverrideState({ key: playerKey, value: null });
  }

  useEffect(() => {
    progressAppliedReference.current = false;
  }, [playerKey]);

  useEffect(() => {
    if (!isMainPlayer) {
      return;
    }

    useStreamOverlayStore.getState().registerTimeGetter(() => {
      const player = playerReference.current;
      if (player && typeof player.currentTime === "number") {
        return player.currentTime;
      }
      return 0;
    });

    return () => {
      useStreamOverlayStore.getState().registerTimeGetter(null);
    };
  }, [isMainPlayer]);

  useEffect(
    () => () => {
      if (!volumeTrackingCleanupReference.current) {
        return;
      }

      volumeTrackingCleanupReference.current();
      volumeTrackingCleanupReference.current = null;
    },
    [playerKey]
  );

  const resolveMediaElement = useCallback((): HTMLMediaElement | null => {
    const playerInstance = playerReference.current as
      | HTMLMediaElement
      | {
          getInternalPlayer?: () => unknown;
        }
      | null;

    if (!playerInstance) {
      return null;
    }

    if (playerInstance instanceof HTMLMediaElement) {
      return playerInstance;
    }

    if (typeof playerInstance.getInternalPlayer === "function") {
      const internalPlayer = playerInstance.getInternalPlayer();
      if (internalPlayer instanceof HTMLMediaElement) {
        return internalPlayer;
      }
    }

    const mediaFromDom =
      playerContainerReference.current?.querySelector("video, audio");

    if (mediaFromDom instanceof HTMLMediaElement) {
      return mediaFromDom;
    }

    return null;
  }, []);

  const setupVolumeTracking = useCallback(() => {
    if (volumeTrackingCleanupReference.current) {
      volumeTrackingCleanupReference.current();
      volumeTrackingCleanupReference.current = null;
    }

    const mediaElement = resolveMediaElement();
    if (!mediaElement) {
      return;
    }

    const handleVolumeChange = () => {
      const newVolume = mediaElement.volume;
      if (typeof newVolume !== "number" || newVolume < 0 || newVolume > 1) {
        return;
      }

      const nextVolume = newVolume * 100;
      const currentVolume = useStreamOverlayStore.getState().localVolume;

      // Эхо от собственного prop volume (обновление с треклиста) не считаем
      // ручной правкой, иначе следующие изменения громкости перестанут
      // применяться к плееру.
      if (Math.abs(nextVolume - currentVolume) > 0.5) {
        useStreamOverlayStore.getState().setLocalVolume(nextVolume);
      }
    };

    mediaElement.addEventListener("volumechange", handleVolumeChange);

    volumeTrackingCleanupReference.current = () => {
      mediaElement.removeEventListener("volumechange", handleVolumeChange);
    };
  }, [resolveMediaElement]);

  useEffect(() => {
    const progressText = playerState.currentTrackProgress;
    if (!progressText) {
      return;
    }

    const target = parseDurationToSeconds(progressText);
    const mediaElement = resolveMediaElement();
    if (!mediaElement || !Number.isFinite(target) || target < 0) {
      return;
    }

    const thresholdSeconds = isMainPlayer ? 2.5 : 1.5;

    if (Math.abs(mediaElement.currentTime - target) > thresholdSeconds) {
      const maximum = maxTrackTimeSeconds > 0 ? maxTrackTimeSeconds : target;
      mediaElement.currentTime = Math.min(Math.max(target, 0), maximum);
      progressAppliedReference.current = true;
    }
  }, [
    isMainPlayer,
    maxTrackTimeSeconds,
    playerKey,
    playerState.currentTrackProgress,
    playerState.state,
    resolveMediaElement,
  ]);

  const handleReady = useCallback(() => {
    const savedProgressSeconds = parseDurationToSeconds(
      playerState.currentTrackProgress
    );

    if (savedProgressSeconds > 0 && !progressAppliedReference.current) {
      const mediaElement = resolveMediaElement();

      if (mediaElement) {
        mediaElement.currentTime = savedProgressSeconds;
        progressAppliedReference.current = true;
      }
    }

    setupVolumeTracking();
  }, [
    playerState.currentTrackProgress,
    resolveMediaElement,
    setupVolumeTracking,
  ]);

  const handleEnded = useCallback(() => {
    if (isMainPlayer) {
      setLocalPlaybackOverrideState({ key: playerKey, value: false });
      void useStreamOverlayStore.getState().notifyEnded(track);
    }
  }, [isMainPlayer, playerKey, track]);

  const handleStart = useCallback(() => {
    if (isMainPlayer) {
      void useStreamOverlayStore.getState().notifyStarted(track);
    }
  }, [isMainPlayer, track]);

  const handleError = useCallback(() => {
    if (isMainPlayer) {
      void useStreamOverlayStore.getState().notifyError(track);
    }
  }, [isMainPlayer, track]);

  const handleProgress = useCallback(
    (state: SyntheticEvent<HTMLVideoElement, Event>) => {
      const playedSeconds = state.currentTarget.currentTime;

      if (isMainPlayer) {
        void useStreamOverlayStore.getState().reportProgress(playedSeconds);
        setCurrentSecondProgress(playedSeconds);
      }
    },
    [isMainPlayer]
  );

  const handlePlay = useCallback(() => {
    ignorePauseUntilReference.current = Date.now() + pauseSuppressionMs;

    if (isMainPlayer) {
      setLocalPlaybackOverrideState({ key: playerKey, value: true });
      void useStreamOverlayStore
        .getState()
        .syncPlaybackState(PlayerStateStateEnum.Playing);
    }
  }, [isMainPlayer, pauseSuppressionMs, playerKey]);

  const handlePlaying = useCallback(() => {
    isBufferingReference.current = false;
    ignorePauseUntilReference.current = Date.now() + pauseSuppressionMs;

    if (isMainPlayer) {
      setLocalPlaybackOverrideState({ key: playerKey, value: true });
      void useStreamOverlayStore
        .getState()
        .syncPlaybackState(PlayerStateStateEnum.Playing);
    }
  }, [isMainPlayer, pauseSuppressionMs, playerKey]);

  const handleWaiting = useCallback(() => {
    isBufferingReference.current = true;
  }, []);

  const handlePause = useCallback(() => {
    if (isBufferingReference.current) {
      return;
    }

    if (Date.now() < ignorePauseUntilReference.current) {
      return;
    }

    if (isMainPlayer) {
      setLocalPlaybackOverrideState({ key: playerKey, value: false });
      void useStreamOverlayStore
        .getState()
        .syncPlaybackState(PlayerStateStateEnum.Paused);
    }
  }, [isMainPlayer, playerKey]);

  const playerProperties = useMemo(
    () => ({
      playing: isTrackPlaying,
      volume: localVolume / 100,
      muted: !isMainPlayer || shouldMute,
      onEnded: handleEnded,
      onStart: handleStart,
      onError: handleError,
      onProgress: handleProgress,
      onPlay: handlePlay,
      onPlaying: handlePlaying,
      onWaiting: handleWaiting,
      onPause: handlePause,
      onReady: handleReady,
    }),
    [
      handleEnded,
      handleError,
      handlePause,
      handlePlay,
      handlePlaying,
      handleProgress,
      handleReady,
      handleStart,
      handleWaiting,
      isMainPlayer,
      isTrackPlaying,
      localVolume,
      shouldMute,
    ]
  );

  const playerElement = useMemo(
    () =>
      sourceUrl ? (
        <ReactPlayer
          ref={playerReference}
          key={playerKey}
          src={sourceUrl}
          {...playerProperties}
          width={playerView.width}
          height={playerView.height}
          controls={playerView.controls}
          style={playerView.style}
        />
      ) : null,
    [
      playerKey,
      playerProperties,
      playerView.controls,
      playerView.height,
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
      currentSecondProgress,
    },
  };
}
