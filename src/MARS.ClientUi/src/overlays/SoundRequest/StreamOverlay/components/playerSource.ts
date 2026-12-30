export type CacheStatus =
  | "none"
  | "queued"
  | "downloading"
  | "ready"
  | "failed"
  | "evicted";

export type MediaKind = "video" | "audio";

export interface PlayableTrack {
  url?: string;
  mediaUrl?: string;
  // Сервер отдаёт эти поля строкой (в том числе из старой БД), поэтому не
  // сужаем их до CacheStatus/MediaKind: известные значения описаны этими типами.
  cacheStatus?: string;
  videoId?: string;
  mediaKind?: string;
}

export interface PlayableTrackIdentity {
  videoId?: string;
}

const EXTERNAL_AUDIO_VIDEO_ID_PREFIXES = [
  "soundcloud:",
  "yandexmusic:",
  "spotify:",
];

/**
 * Внешние аудио-треки (SoundCloud, Яндекс.Музыка, Spotify) получают VideoId вида
 * `{источник}:{id}`. Если у трека готово видео (Spotify с YouTube-роликом), он
 * ведёт себя как обычный видео-трек.
 */
export function isExternalAudioTrack(
  track: PlayableTrack | PlayableTrackIdentity | undefined
): boolean {
  if ((track as PlayableTrack | undefined)?.mediaKind === "video") {
    return false;
  }

  const videoId = track?.videoId;

  return (
    videoId !== undefined &&
    EXTERNAL_AUDIO_VIDEO_ID_PREFIXES.some(prefix => videoId.startsWith(prefix))
  );
}

/**
 * YouTube-трек, у которого в медиакеше только аудио-дорожка.
 *
 * В режиме видео такой трек нельзя показать картинкой: вместо пустого кадра
 * показываем обложку и подпись, а media-элемент продолжает играть звук.
 * Внешние аудио-треки сюда не входят — у них своя ветка без подписи.
 */
export function isAudioOnlyVideoTrack(
  track: PlayableTrack | undefined
): boolean {
  return (
    track?.mediaKind === "audio" &&
    !isExternalAudioTrack(track) &&
    Boolean(track.videoId)
  );
}

/**
 * Трек ещё не готов к воспроизведению из медиакеша.
 *
 * Внешний аудио-трек тоже ждёт `mediaUrl`: играть страницу SoundCloud или
 * Яндекс.Музыки в media-элементе нельзя. Для YouTube (`videoId` непустой) ждём
 * даже при `cacheStatus === "none"` — так выглядит трек из старой БД до первого Ensure.
 */
export function isWaitingForCache(track: PlayableTrack | undefined): boolean {
  if (!track || track.mediaUrl) {
    return false;
  }

  if (isExternalAudioTrack(track)) {
    return true;
  }

  if (track.videoId) {
    return true;
  }

  return track.cacheStatus !== undefined && track.cacheStatus !== "none";
}

/**
 * Источник для медиаплеера.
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
 * `mediaUrl`, ключ меняется и плеер перезапускается уже на новом файле.
 */
export function buildPlayerKey(
  queueItemId: string | undefined,
  track: PlayableTrack | undefined
): string {
  const source = track?.mediaUrl ?? track?.url ?? track?.videoId ?? "no-source";

  return `${queueItemId ?? "track"}:${source}`;
}

/** Подпись состояния ожидания кеша для оверлея. */
export function getPlayerWaitingLabel(cacheStatus?: string): string {
  return cacheStatus === "failed"
    ? "Не удалось подготовить трек"
    : "Готовится…";
}
