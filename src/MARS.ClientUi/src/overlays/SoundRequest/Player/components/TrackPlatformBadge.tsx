/* eslint-disable unicorn/no-null -- отсутствующая платформа намеренно даёт null-рендер */

import { assetUrl } from "@/shared/utils/publicAsset";

import {
  resolveTrackPlatform,
  type TrackPlatform,
  type TrackPlatformSource,
} from "../utils";

const PLATFORM_LABELS: Record<TrackPlatform, string> = {
  youtube: "YouTube",
  soundcloud: "SoundCloud",
  yandexmusic: "Яндекс.Музыка",
  spotify: "Spotify",
};

const PLATFORM_ICONS: Record<TrackPlatform, string> = {
  youtube: assetUrl("icons/providers/youtube.svg"),
  soundcloud: assetUrl("icons/providers/soundcloud.svg"),
  yandexmusic: assetUrl("icons/providers/yandex-music.svg"),
  spotify: assetUrl("icons/providers/spotify.svg"),
};

interface TrackPlatformBadgeProperties {
  track?: TrackPlatformSource | null;
  platform?: TrackPlatform | null;
  className?: string;
  size?: number;
}

export function TrackPlatformBadge({
  track,
  platform,
  className,
  size = 24,
}: TrackPlatformBadgeProperties) {
  const resolvedPlatform =
    platform === undefined ? resolveTrackPlatform(track) : platform;

  if (!resolvedPlatform) {
    return null;
  }

  return (
    <span
      className={className}
      data-testid="track-platform"
      data-platform={resolvedPlatform}
    >
      <img
        src={PLATFORM_ICONS[resolvedPlatform]}
        alt=""
        aria-hidden="true"
        width={size}
        height={size}
      />
      <span>{PLATFORM_LABELS[resolvedPlatform]}</span>
    </span>
  );
}
