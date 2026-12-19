import { useEffect, useMemo } from "react";
import { useShallow } from "zustand/react/shallow";

import {
  BaseTrackInfo,
  PlayerState,
  PlayerStateStateEnum,
  PlayerStateVideoStateEnum,
  QueueItem,
} from "@/shared/api";

import { usePlayerStore } from "../stores/usePlayerStore";
import { useTrackProgress } from "../Classic/useTrackProgress";
import { formatDuration, parseDurationToSeconds } from "../utils";

import { formatClock } from "./clock";

export interface PlayerTransportSnapshot {
  playerState: PlayerState | null;
  currentTrack: BaseTrackInfo | null;
  currentQueueItem: QueueItem | null;
  currentQueueItemId?: string;
  isPlaying: boolean;
  isPaused: boolean;
  isStopped: boolean;
  isMuted: boolean;
  videoState: PlayerStateVideoStateEnum;
  volume: number;
  loading: boolean;
  actions: ReturnType<typeof usePlayerStore.getState>["actions"];
  /** Длительность текущего трека в секундах. */
  durationSeconds: number;
  /** Пройденная часть трека в секундах. */
  elapsedSeconds: number;
  /** Пройденная часть трека, 0…1. */
  progressRatio: number;
  elapsedLabel: string;
  durationLabel: string;
  remainingLabel: string;
}

/**
 * Всё, что нужно блоку «сейчас играет» любой раскладки пульта.
 *
 * Раскладки читают один и тот же стор, но не должны повторять подсчёт
 * прогресса и подписки на поля: расхождение в поведении полосы прогресса
 * между пультами выглядит как баг плеера, а не как особенность оформления.
 */
export const usePlayerTransport = (): PlayerTransportSnapshot => {
  const {
    playerState,
    volume,
    loading,
    actions,
    seekPreviewRatio,
    currentTrack,
    currentQueueItem,
    currentQueueItemId,
    state,
    videoState,
    isMuted,
    trackDuration,
    currentTrackProgress,
  } = usePlayerStore(
    useShallow(storeState => ({
      playerState: storeState.playerState,
      volume: storeState.volume,
      loading: storeState.loading,
      actions: storeState.actions,
      seekPreviewRatio: storeState.seekPreviewRatio,
      currentTrack: storeState.playerState?.currentQueueItem?.track ?? null,
      currentQueueItem: storeState.playerState?.currentQueueItem ?? null,
      currentQueueItemId: storeState.playerState?.currentQueueItem?.id,
      state: storeState.playerState?.state,
      videoState:
        storeState.playerState?.videoState ?? PlayerStateVideoStateEnum.Video,
      isMuted: storeState.playerState?.isMuted ?? false,
      trackDuration: storeState.playerState?.currentQueueItem?.track?.duration,
      currentTrackProgress: storeState.playerState?.currentTrackProgress,
    }))
  );

  const isPlaying = state === PlayerStateStateEnum.Playing;
  const durationSeconds = parseDurationToSeconds(trackDuration);
  const liveProgressRatio = useTrackProgress({
    durationSec: durationSeconds,
    isPlaying,
    trackId: currentTrack?.id,
    initialProgress: currentTrackProgress,
  });
  const progressRatio =
    seekPreviewRatio === null ? liveProgressRatio : seekPreviewRatio;
  const elapsedSeconds = Math.round(progressRatio * durationSeconds);

  useEffect(() => {
    usePlayerStore.getState().setPlaybackElapsedSeconds(elapsedSeconds);
  }, [elapsedSeconds]);

  return useMemo(
    () => ({
      playerState,
      currentTrack,
      currentQueueItem,
      currentQueueItemId,
      isPlaying,
      isPaused: state === PlayerStateStateEnum.Paused,
      isStopped: state === PlayerStateStateEnum.Stopped,
      isMuted,
      videoState,
      volume,
      loading,
      actions,
      seekPreviewRatio,
      durationSeconds,
      elapsedSeconds,
      progressRatio,
      elapsedLabel: formatClock(elapsedSeconds),
      durationLabel: trackDuration ? formatDuration(trackDuration) : "0:00",
      remainingLabel: formatClock(
        Math.max(durationSeconds - elapsedSeconds, 0)
      ),
    }),
    [
      playerState,
      currentTrack,
      currentQueueItem,
      currentQueueItemId,
      isPlaying,
      state,
      isMuted,
      videoState,
      volume,
      loading,
      actions,
      durationSeconds,
      elapsedSeconds,
      progressRatio,
      trackDuration,
    ]
  );
};

export interface PlayerRequesterSummary {
  twitchId: string;
  displayName: string;
  requestCount: number;
  lastRequestedAt: string;
}

export interface PlayerQueueSnapshot {
  queue: QueueItem[];
  history: QueueItem[];
  /** Очередь без текущего трека — то, что реально играет дальше. */
  upNext: QueueItem[];
  currentQueueItem: QueueItem | null;
  queuedCount: number;
  totalDurationSeconds: number;
  totalDurationLabel: string;
  requesters: PlayerRequesterSummary[];
}

const collectRequesters = (
  items: readonly QueueItem[]
): PlayerRequesterSummary[] => {
  const aggregated = new Map<string, PlayerRequesterSummary>();

  for (const item of items) {
    const twitchId = item.requestedByTwitchId?.trim() || "неизвестно";
    const displayName = item.requestedByDisplayName?.trim() || "";
    const existing = aggregated.get(twitchId);

    if (existing) {
      existing.requestCount += 1;
      if (!existing.displayName && displayName) {
        existing.displayName = displayName;
      }
      if (item.requestedAt > existing.lastRequestedAt) {
        existing.lastRequestedAt = item.requestedAt;
      }
      continue;
    }

    aggregated.set(twitchId, {
      twitchId,
      displayName,
      requestCount: 1,
      lastRequestedAt: item.requestedAt,
    });
  }

  return [...aggregated.values()].sort(
    (left, right) => right.requestCount - left.requestCount
  );
};

/**
 * Очередь, история и производные сводки для списков раскладок пульта.
 */
export const usePlayerQueueSnapshot = (): PlayerQueueSnapshot => {
  const { queue, history, currentQueueItemId } = usePlayerStore(
    useShallow(storeState => ({
      queue: storeState.queue,
      history: storeState.history,
      currentQueueItemId: storeState.playerState?.currentQueueItem?.id,
    }))
  );

  return useMemo(() => {
    const upNext = queue.filter(item => item.id !== currentQueueItemId);
    const totalDurationSeconds = upNext.reduce(
      (total, item) =>
        total + parseDurationToSeconds(item.track?.duration ?? "PT0S"),
      0
    );

    return {
      queue,
      history,
      upNext,
      currentQueueItem:
        queue.find(item => item.id === currentQueueItemId) ?? null,
      queuedCount: upNext.length,
      totalDurationSeconds,
      totalDurationLabel: formatClock(totalDurationSeconds),
      requesters: collectRequesters([...upNext, ...history]),
    };
  }, [queue, history, currentQueueItemId]);
};
