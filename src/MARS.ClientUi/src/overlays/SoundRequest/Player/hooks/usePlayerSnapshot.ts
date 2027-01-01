import { useEffect, useMemo } from "react";
import { useShallow } from "zustand/react/shallow";

import {
  BaseTrackInfo,
  PlayerState,
  PlayerStateStateEnum,
  PlayerStateVideoStateEnum,
  QueueItem,
} from "@/shared/api";

import {
  browserTrackToBaseTrackInfo,
  useBrowserTrackViewModel,
  type BrowserTrackViewModel,
} from "../../shared";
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
  /** Трек играет в браузере, а не в SoundRequest. */
  isBrowserTrack: boolean;
  browserTrack: BrowserTrackViewModel | null;
  /** Транспортные контролы (play/pause/stop/skip/seek) недоступны. */
  trackControlsDisabled: boolean;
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

  const browserTrackSource = playerState?.browserTrack ?? null;
  const isBrowserTrack = Boolean(browserTrackSource) && !currentQueueItem;
  const browserTrack = useBrowserTrackViewModel(
    isBrowserTrack ? browserTrackSource : null
  );
  const displayTrack = useMemo(() => {
    if (browserTrack && browserTrackSource) {
      return browserTrackToBaseTrackInfo(browserTrackSource, browserTrack);
    }

    return currentTrack;
  }, [browserTrack, browserTrackSource, currentTrack]);

  const isPlaying = isBrowserTrack
    ? true
    : state === PlayerStateStateEnum.Playing;
  const soundTrackDurationSeconds = parseDurationToSeconds(trackDuration);
  const liveProgressRatio = useTrackProgress({
    durationSec: soundTrackDurationSeconds,
    isPlaying: !isBrowserTrack && isPlaying,
    trackId: isBrowserTrack ? undefined : currentTrack?.id,
    initialProgress: currentTrackProgress,
  });
  const durationSeconds = browserTrack
    ? (browserTrack.durationSeconds ?? 0)
    : soundTrackDurationSeconds;
  const progressRatio = browserTrack
    ? browserTrack.progressRatio
    : seekPreviewRatio === null
      ? liveProgressRatio
      : seekPreviewRatio;
  const elapsedSeconds = browserTrack
    ? browserTrack.elapsedSeconds
    : Math.round(progressRatio * durationSeconds);
  const trackControlsDisabled = Boolean(browserTrack) || loading || !actions;

  useEffect(() => {
    usePlayerStore.getState().setPlaybackElapsedSeconds(elapsedSeconds);
  }, [elapsedSeconds]);

  return useMemo(
    () => ({
      playerState,
      currentTrack: displayTrack,
      currentQueueItem,
      currentQueueItemId,
      isPlaying,
      isPaused: isBrowserTrack ? false : state === PlayerStateStateEnum.Paused,
      isStopped: isBrowserTrack
        ? false
        : state === PlayerStateStateEnum.Stopped,
      isMuted,
      videoState,
      volume,
      loading,
      actions,
      seekPreviewRatio,
      durationSeconds,
      elapsedSeconds,
      progressRatio,
      elapsedLabel: browserTrack
        ? browserTrack.elapsedLabel
        : formatClock(elapsedSeconds),
      durationLabel: browserTrack
        ? browserTrack.durationLabel
        : trackDuration
          ? formatDuration(trackDuration)
          : "0:00",
      remainingLabel: browserTrack
        ? browserTrack.hasDuration
          ? formatClock(Math.max(durationSeconds - elapsedSeconds, 0))
          : ""
        : formatClock(Math.max(durationSeconds - elapsedSeconds, 0)),
      isBrowserTrack,
      browserTrack,
      trackControlsDisabled,
    }),
    [
      playerState,
      displayTrack,
      currentQueueItem,
      currentQueueItemId,
      isPlaying,
      isBrowserTrack,
      browserTrack,
      state,
      isMuted,
      videoState,
      volume,
      loading,
      actions,
      durationSeconds,
      elapsedSeconds,
      progressRatio,
      seekPreviewRatio,
      trackDuration,
      trackControlsDisabled,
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
