/* eslint-disable unicorn/no-null -- поля контракта browserTrack nullable */
import { useEffect, useState } from "react";

import type { BaseTrackInfo, BrowserTrackInfo } from "@/shared/api";

export type BrowserTrackSource = "youtube" | "yandex-music" | "soundcloud";

export const BROWSER_TRACK_BADGE_LABEL = "Браузер";

const PLATFORM_LABELS: Record<BrowserTrackSource, string> = {
  youtube: "YouTube",
  "yandex-music": "Яндекс.Музыка",
  soundcloud: "SoundCloud",
};

export const formatBrowserTrackPlatformLabel = (source: string): string =>
  PLATFORM_LABELS[source as BrowserTrackSource] ?? source;

const formatClock = (totalSeconds: number): string => {
  const safe = Number.isFinite(totalSeconds) ? Math.max(totalSeconds, 0) : 0;
  const minutes = Math.floor(safe / 60);
  const seconds = Math.floor(safe % 60);

  return `${minutes}:${String(seconds).padStart(2, "0")}`;
};

export interface BrowserTrackViewModel {
  id: string;
  source: BrowserTrackSource;
  badgeLabel: string;
  platformLabel: string;
  title: string;
  artist: string | null;
  artistLabel: string;
  album: string | null;
  subtitle: string;
  artworkUrl?: string;
  url?: string;
  durationSeconds: number | null;
  hasDuration: boolean;
  elapsedSeconds: number;
  elapsedLabel: string;
  durationLabel: string;
  timeLabel: string;
  progressRatio: number;
  reportedAtUtc: string;
  isPlaying: true;
}

export const hasValidBrowserTrackDuration = (
  durationSeconds: number | null | undefined
): durationSeconds is number =>
  typeof durationSeconds === "number" &&
  Number.isFinite(durationSeconds) &&
  durationSeconds > 0;

/**
 * Позиция трека браузера: сервер присылает позицию на момент reportedAtUtc,
 * дальше она достраивается по часам браузера и ограничивается длительностью.
 */
export const computeBrowserTrackElapsedSeconds = (
  track: Pick<
    BrowserTrackInfo,
    "positionSeconds" | "durationSeconds" | "reportedAtUtc"
  >,
  nowMs: number = Date.now()
): number => {
  const reportedMs = Date.parse(track.reportedAtUtc);
  const elapsedSinceReport = Number.isFinite(reportedMs)
    ? Math.max(0, (nowMs - reportedMs) / 1000)
    : 0;
  const reportedPosition = Number.isFinite(track.positionSeconds)
    ? track.positionSeconds
    : 0;
  const raw = Math.max(0, reportedPosition + elapsedSinceReport);

  return hasValidBrowserTrackDuration(track.durationSeconds)
    ? Math.min(raw, track.durationSeconds)
    : raw;
};

export const buildBrowserTrackViewModel = (
  track: BrowserTrackInfo,
  nowMs: number = Date.now()
): BrowserTrackViewModel => {
  const hasDuration = hasValidBrowserTrackDuration(track.durationSeconds);
  const durationSeconds = hasDuration ? track.durationSeconds! : null;
  const elapsedSeconds = computeBrowserTrackElapsedSeconds(track, nowMs);
  const title = track.title.trim() || "Без названия";
  const artist = track.artist?.trim() || null;
  const album = track.album?.trim() || null;
  const artistLabel = artist ?? "Неизвестный исполнитель";
  const elapsedLabel = formatClock(elapsedSeconds);
  const durationLabel = hasDuration ? formatClock(durationSeconds!) : "—";
  const progressRatio =
    hasDuration && durationSeconds !== null
      ? Math.min(Math.max(elapsedSeconds / durationSeconds, 0), 1)
      : 0;

  return {
    id: `browser:${track.source}:${title}:${artistLabel}`,
    source: track.source as BrowserTrackSource,
    badgeLabel: BROWSER_TRACK_BADGE_LABEL,
    platformLabel: formatBrowserTrackPlatformLabel(track.source),
    title,
    artist,
    artistLabel,
    album,
    subtitle: album ? `${artistLabel} · ${album}` : artistLabel,
    artworkUrl: track.artworkUrl?.trim() || undefined,
    url: track.url?.trim() || undefined,
    durationSeconds,
    hasDuration,
    elapsedSeconds,
    elapsedLabel,
    durationLabel,
    timeLabel: hasDuration
      ? `${elapsedLabel} / ${durationLabel}`
      : elapsedLabel,
    progressRatio,
    reportedAtUtc: track.reportedAtUtc,
    isPlaying: true,
  };
};

export const browserTrackToBaseTrackInfo = (
  track: BrowserTrackInfo,
  view: BrowserTrackViewModel = buildBrowserTrackViewModel(track)
): BaseTrackInfo => ({
  id: view.id,
  trackName: view.title,
  title: view.title,
  authors: view.artist ? [view.artist] : [],
  duration:
    view.hasDuration && view.durationSeconds !== null
      ? `PT${view.durationSeconds}S`
      : "",
  url: view.url ?? "",
  artworkUrl: view.artworkUrl,
  lastTimePlays: track.reportedAtUtc,
  cacheStatus: "browser",
  isDeleted: false,
  createdAt: track.reportedAtUtc,
  updatedAt: track.reportedAtUtc,
  mediaKind: "audio",
});

export const useBrowserTrackViewModel = (
  track: BrowserTrackInfo | null | undefined,
  intervalMs = 250
): BrowserTrackViewModel | null => {
  const [nowMs, setNowMs] = useState(() => Date.now());
  const reportedAtUtc = track?.reportedAtUtc;
  const hasTrack = Boolean(track);

  useEffect(() => {
    if (!hasTrack) {
      return;
    }

    const timeoutId = setTimeout(() => setNowMs(Date.now()), 0);
    const intervalId = setInterval(() => setNowMs(Date.now()), intervalMs);

    return () => {
      clearTimeout(timeoutId);
      clearInterval(intervalId);
    };
  }, [hasTrack, intervalMs, reportedAtUtc]);

  return track ? buildBrowserTrackViewModel(track, nowMs) : null;
};
