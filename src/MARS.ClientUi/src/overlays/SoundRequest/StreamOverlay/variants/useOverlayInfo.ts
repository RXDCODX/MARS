import { useEffect, useState } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";

import {
  resolveTwitchDisplayName,
  useTwitchUserProfile,
} from "../../Player/hooks/useTwitchUserProfile";
import { useTrustedProgress } from "../../shared/useTrustedProgress";
import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import { parseDurationToSeconds } from "../utils/parseDuration";

export interface OverlayTrackInfo {
  hasTrack: boolean;
  title: string;
  authors: string;
  requester: string;
  requesterAvatarUrl?: string;
  requesterColor?: string;
  artworkUrl?: string;
  durationSeconds: number;
  durationLabel: string;
  elapsedSeconds: number;
  elapsedLabel: string;
  progressRatio: number;
  isVideoMode: boolean;
  isAudioOnly: boolean;
}

const formatClock = (totalSeconds: number): string => {
  const safe = Number.isFinite(totalSeconds) ? Math.max(totalSeconds, 0) : 0;
  const minutes = Math.floor(safe / 60);
  const seconds = Math.floor(safe % 60);

  return `${minutes}:${String(seconds).padStart(2, "0")}`;
};

/**
 * Данные плашки оверлея.
 *
 * Если плеер смонтирован, берётся только его фактический `currentTime`
 * (включая 0). Пока плеера нет, используется последний подтверждённый сервером
 * прогресс с ограниченным доверием 0.5 с — без бесконечной экстраполяции.
 */
export const useOverlayInfo = (): OverlayTrackInfo => {
  const { playerState, currentProgressSeconds, getCurrentTimeRef } =
    useStreamOverlayStore(
      useShallow(state => ({
        playerState: state.playerState,
        getCurrentTimeRef: state.getCurrentTimeRef,
        currentProgressSeconds: state.currentProgressSeconds,
      }))
    );

  const currentQueueItem = playerState?.currentQueueItem;
  const track = currentQueueItem?.track;
  const requesterProfile = useTwitchUserProfile(
    currentQueueItem?.requestedByTwitchId
  );
  const durationSeconds = parseDurationToSeconds(track?.duration);
  const videoState = playerState?.videoState ?? PlayerStateVideoStateEnum.Video;
  const isPlaying = playerState?.state === PlayerStateStateEnum.Playing;
  const trackKey = track?.id ?? currentQueueItem?.id ?? "";
  const hasLiveTime = Boolean(getCurrentTimeRef);
  const [liveTime, setLiveTime] = useState<{
    key: string;
    seconds: number;
  } | null>(null);
  const liveElapsedSeconds =
    liveTime?.key === trackKey ? liveTime.seconds : null;

  const trustedElapsedSeconds = useTrustedProgress({
    durationSeconds,
    confirmedSeconds: currentProgressSeconds,
    isPlaying,
    trackKey,
    enabled: durationSeconds > 0 && !hasLiveTime,
  });

  useEffect(() => {
    if (!getCurrentTimeRef || durationSeconds <= 0) {
      return;
    }

    let frameId = 0;
    let lastWholeSecond = -1;

    const tick = () => {
      const seconds = getCurrentTimeRef();

      if (Number.isFinite(seconds) && seconds >= 0) {
        const whole = Math.floor(seconds);

        // Обновляем состояние раз в секунду, а не на каждом кадре: плашке
        // достаточно секундной точности, а ререндер на 60 fps греет OBS.
        if (whole !== lastWholeSecond) {
          lastWholeSecond = whole;
          setLiveTime({ key: trackKey, seconds });
        }
      }

      frameId = requestAnimationFrame(tick);
    };

    frameId = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(frameId);
  }, [durationSeconds, getCurrentTimeRef, trackKey]);

  const elapsedSeconds = hasLiveTime
    ? (liveElapsedSeconds ?? trustedElapsedSeconds)
    : trustedElapsedSeconds;
  const boundedElapsed = Math.min(elapsedSeconds, durationSeconds || 0);
  const progressRatio =
    durationSeconds > 0 ? Math.min(boundedElapsed / durationSeconds, 1) : 0;

  return {
    hasTrack: Boolean(track),
    title: track?.trackName ?? "Ничего не играет",
    authors: track?.authors?.join(", ") ?? "Неизвестный автор",
    requester: resolveTwitchDisplayName(
      currentQueueItem?.requestedByDisplayName,
      requesterProfile,
      currentQueueItem?.requestedByTwitchId,
      "аноним"
    ),
    requesterAvatarUrl: requesterProfile?.profileImageUrl,
    requesterColor: requesterProfile?.chatColor,
    artworkUrl: track?.artworkUrl,
    durationSeconds,
    durationLabel: formatClock(durationSeconds),
    elapsedSeconds: boundedElapsed,
    elapsedLabel: formatClock(boundedElapsed),
    progressRatio,
    isVideoMode: videoState === PlayerStateVideoStateEnum.Video,
    isAudioOnly: videoState === PlayerStateVideoStateEnum.AudioOnly,
  };
};
