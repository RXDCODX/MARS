import type { CacheStatus } from "@/shared/api";

export interface PlayableTrack {
  url?: string;
  mediaUrl?: string;
  cacheStatus?: CacheStatus;
  videoId?: string;
}

/**
 * Трек ещё не готов к воспроизведению из медиакеша.
 *
 * Пока кеш не отдал `mediaUrl`, играть исходный YouTube-адрес нельзя: это и был
 * прежний обходной путь, который на стриме упирался в недоступный iframe.
 * Для YouTube (`videoId` непустой) ждём даже при `cacheStatus === "none"` —
 * так выглядит трек из старой БД до первого Ensure. Spotify/SoundCloud
 * (`videoId` пуст) играют `url`: это и есть их источник.
 */
export function isWaitingForCache(track: PlayableTrack | undefined): boolean {
  if (!track || track.mediaUrl) {
    return false;
  }

  if (track.videoId) {
    return true;
  }

  return track.cacheStatus !== undefined && track.cacheStatus !== "none";
}

/**
 * Источник для ReactPlayer.
 *
 * Приоритет у `mediaUrl` из медиакеша; пока его нет и кеш не готов, источника
 * нет вовсе — так плеер не начинает загрузку исходного URL.
 */
export function resolvePlayerSource(
  track: PlayableTrack | undefined
): string | undefined {
  if (!track) {
    return undefined;
  }

  if (track.mediaUrl) {
    return track.mediaUrl;
  }

  return isWaitingForCache(track) ? undefined : track.url;
}

/**
 * Ключ экземпляра плеера.
 *
 * Включает источник, а не только элемент очереди: когда кеш досылает
 * `mediaUrl`, ключ меняется и ReactPlayer перезапускается уже на новом файле.
 */
export function buildPlayerKey(
  queueItemId: string | undefined,
  track: PlayableTrack | undefined
): string {
  const source = track?.mediaUrl ?? track?.url ?? track?.videoId ?? "no-source";

  return `${queueItemId ?? "track"}:${source}`;
}

/** Подпись состояния ожидания кеша для оверлея. */
export function getPlayerWaitingLabel(cacheStatus?: CacheStatus): string {
  return cacheStatus === "failed"
    ? "Не удалось подготовить трек"
    : "Готовится…";
}
