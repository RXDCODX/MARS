/* eslint-disable unicorn/no-null -- неизвестный источник по контракту резолвится как null */

export type TrackPlatform = "youtube" | "soundcloud" | "yandexmusic";

export interface TrackPlatformSource {
  videoId?: string | null;
  url?: string | null;
}

const YOUTUBE_VIDEO_ID_PATTERN = /^[A-Za-z0-9_-]{11}$/;

const parseUrl = (value: string): URL | null => {
  try {
    return new URL(value);
  } catch {
    try {
      return new URL(`https://${value}`);
    } catch {
      return null;
    }
  }
};

const platformFromUrl = (value?: string | null): TrackPlatform | null => {
  const trimmed = value?.trim();

  if (!trimmed) {
    return null;
  }

  const parsed = parseUrl(trimmed);
  const hostname = parsed?.hostname.toLowerCase();

  if (!hostname) {
    return null;
  }

  if (
    hostname === "youtu.be" ||
    hostname === "youtube.com" ||
    hostname.endsWith(".youtube.com") ||
    hostname === "youtube-nocookie.com" ||
    hostname.endsWith(".youtube-nocookie.com")
  ) {
    return "youtube";
  }

  if (
    hostname === "soundcloud.com" ||
    hostname.endsWith(".soundcloud.com") ||
    hostname === "snd.sc"
  ) {
    return "soundcloud";
  }

  if (
    hostname === "music.yandex.ru" ||
    hostname === "music.yandex.com" ||
    hostname === "music.yandex.kz" ||
    hostname === "music.yandex.by" ||
    hostname === "music.yandex.uz"
  ) {
    return "yandexmusic";
  }

  if (
    (hostname === "yandex.ru" ||
      hostname.endsWith(".yandex.ru") ||
      hostname === "yandex.com" ||
      hostname.endsWith(".yandex.com")) &&
    parsed?.pathname.toLowerCase().startsWith("/music")
  ) {
    return "yandexmusic";
  }

  return null;
};

/**
 * Платформа трека: сначала по `videoId` (новые записи), затем по `url`
 * (старые записи без префикса). Неизвестный источник — `null`.
 */
export const resolveTrackPlatform = (
  track?: TrackPlatformSource | null
): TrackPlatform | null => {
  if (!track) {
    return null;
  }

  const videoId = track.videoId?.trim();

  if (videoId) {
    const normalized = videoId.toLowerCase();

    if (normalized.startsWith("soundcloud:")) {
      return "soundcloud";
    }

    if (normalized.startsWith("yandexmusic:")) {
      return "yandexmusic";
    }

    if (YOUTUBE_VIDEO_ID_PATTERN.test(videoId)) {
      return "youtube";
    }

    const platformFromVideoIdUrl = platformFromUrl(videoId);

    if (platformFromVideoIdUrl) {
      return platformFromVideoIdUrl;
    }
  }

  return platformFromUrl(track.url);
};
