/* eslint-disable unicorn/no-null -- неизвестный источник по контракту резолвится как null */

export type TrackPlatform = "youtube" | "soundcloud" | "yandexmusic" | "spotify";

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

const isYoutubeVideoUrl = (parsed: URL, hostname: string): boolean => {
  const pathname = parsed.pathname.toLowerCase();
  const segments = pathname.split("/").filter(Boolean);

  if (hostname === "youtu.be") {
    return segments.length > 0;
  }

  if (pathname.replace(/\/+$/, "") === "/watch") {
    return Boolean(parsed.searchParams.get("v")?.trim());
  }

  if (segments.length < 2) {
    return false;
  }

  return ["embed", "shorts", "live", "v"].includes(segments[0] ?? "");
};

const platformFromUrl = (value?: string | null): TrackPlatform | null => {
  const trimmed = value?.trim();

  if (!trimmed) {
    return null;
  }

  const parsed = parseUrl(trimmed);
  const hostname = parsed?.hostname.toLowerCase();

  if (!parsed || !hostname) {
    return null;
  }

  const pathname = parsed.pathname.toLowerCase();

  if (
    hostname === "youtu.be" ||
    hostname === "youtube.com" ||
    hostname.endsWith(".youtube.com") ||
    hostname === "youtube-nocookie.com" ||
    hostname.endsWith(".youtube-nocookie.com")
  ) {
    return isYoutubeVideoUrl(parsed, hostname) ? "youtube" : null;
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
    (pathname === "/music" || pathname.startsWith("/music/"))
  ) {
    return "yandexmusic";
  }

  if (hostname === "open.spotify.com") {
    const segments = pathname.split("/").filter(Boolean);
    const trackIndex = segments[0]?.startsWith("intl-") ? 1 : 0;

    return segments.length === trackIndex + 2 &&
      segments[trackIndex] === "track"
      ? "spotify"
      : null;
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

    if (normalized.startsWith("spotify:")) {
      return "spotify";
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
