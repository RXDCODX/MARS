import { useEffect, useState } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateVideoStateEnum } from "@/shared/api";

import {
  resolveTwitchDisplayName,
  useTwitchUserProfile,
} from "../../Player/hooks/useTwitchUserProfile";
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
 * Прогресс берётся из живого времени ReactPlayer (`getCurrentTimeRef`), а если
 * плеер ещё не смонтирован — из последнего значения в сторе. Без второго
 * источника истории и пустые состояния показывали бы нулевой прогресс.
 */
export const useOverlayInfo = (): OverlayTrackInfo => {
  const { playerState, currentProgressSeconds, getCurrentTimeRef } =
    useStreamOverlayStore(
      useShallow(state => ({
        playerState: state.playerState,
        currentProgressSeconds: state.currentProgressSeconds,
        getCurrentTimeRef: state.getCurrentTimeRef,
      }))
    );

  const currentQueueItem = playerState?.currentQueueItem;
  const track = currentQueueItem?.track;
  const requesterProfile = useTwitchUserProfile(
    currentQueueItem?.requestedByTwitchId
  );
  const durationSeconds = parseDurationToSeconds(track?.duration);
  const videoState = playerState?.videoState ?? PlayerStateVideoStateEnum.Video;

  const [elapsedSeconds, setElapsedSeconds] = useState(() =>
    Math.max(currentProgressSeconds, 0)
  );

  useEffect(() => {
    setElapsedSeconds(Math.max(currentProgressSeconds, 0));
  }, [currentProgressSeconds]);

  useEffect(() => {
    if (!durationSeconds) {
      return;
    }

    let frameId = 0;
    let lastWholeSecond = -1;

    const tick = () => {
      const store = useStreamOverlayStore.getState();
      const getTime = store.getCurrentTimeRef;
      const seconds = getTime ? getTime() : null;
      const stored = store.currentProgressSeconds;

      // Плеер может ещё не отдать время (только что смонтирован) — тогда
      // опираемся на последнее известное значение из стора, иначе плашка
      // показывает 0:00 при играющем треке.
      const effective = seconds !== null && seconds > 0 ? seconds : stored;

      if (effective !== null && effective >= 0) {
        const whole = Math.floor(effective);

        // Обновляем состояние раз в секунду, а не на каждом кадре: плашке
        // достаточно секундной точности, а ререндер на 60 fps греет OBS.
        if (whole !== lastWholeSecond) {
          lastWholeSecond = whole;
          setElapsedSeconds(effective);
        }
      }

      frameId = requestAnimationFrame(tick);
    };

    frameId = requestAnimationFrame(tick);

    return () => cancelAnimationFrame(frameId);
  }, [durationSeconds, getCurrentTimeRef]);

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
