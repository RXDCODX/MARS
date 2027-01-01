import { Music2 } from "lucide-react";
import type { ReactElement } from "react";

import type { QueueItem } from "@/shared/api";

import {
  isAudioOnlyVideoTrack,
  isExternalAudioTrack,
} from "../../components/playerSource";
import { useStreamMediaPlayer } from "../../components/useStreamMediaPlayer";
import { useUnifiedPlayerViewModel } from "../../components/useUnifiedPlayerViewModel";
import styles from "./OverlayPrimitives.module.scss";

interface OverlayVideoProperties {
  className?: string;
  /** В не-видео режимах плеер остаётся смонтированным, чтобы звук не прерывался. */
  isHidden?: boolean;
}

interface OverlayVideoPlayerProperties extends OverlayVideoProperties {
  currentTrack: NonNullable<QueueItem["track"]>;
  queueItemId?: string;
  playerState: ReturnType<typeof useUnifiedPlayerViewModel>["playerState"];
  isMainPlayer: boolean;
  localVolume: number;
}

function OverlayVideoPlayer({
  className,
  isHidden = false,
  currentTrack,
  queueItemId,
  playerState,
  isMainPlayer,
  localVolume,
}: OverlayVideoPlayerProperties): ReactElement | null {
  const { playerContainerRef, playbackInfo } = useStreamMediaPlayer({
    track: currentTrack,
    queueItemId,
    playerState,
    isMainPlayer,
    localVolume,
    // В OBS никто не нажимает кнопки в кадре, а родная панель YouTube на
    // карточке 400 px съедает четверть виджета: заголовок ролика, канал,
    // «Другие видео». Управление остаётся на пульте.
    playerView: { width: "100%", height: "100%" },
  });

  const isYouTubeAudioOnly = !isHidden && isAudioOnlyVideoTrack(currentTrack);
  const hidesPlayer =
    !isHidden &&
    (isExternalAudioTrack(currentTrack) || isAudioOnlyVideoTrack(currentTrack));
  const showsCover =
    hidesPlayer && (isYouTubeAudioOnly || Boolean(currentTrack.artworkUrl));

  return (
    <div
      ref={playerContainerRef}
      className={[
        styles.videoRoot,
        className,
        isHidden ? styles.hiddenPlayer : null,
      ]
        .filter(Boolean)
        .join(" ")}
      data-testid="overlay-video"
      data-hidden={isHidden ? "true" : "false"}
    >
      <div
        ref={playerContainerRef}
        className={hidesPlayer ? styles.hiddenPlayer : styles.playerLayer}
      />

      {showsCover && (
        <div className={styles.audioCover} data-testid="overlay-audio-cover">
          {currentTrack.artworkUrl ? (
            <img
              src={currentTrack.artworkUrl}
              alt=""
              className={styles.audioCoverImage}
            />
          ) : (
            <span
              className={styles.audioCoverPlaceholder}
              data-testid="overlay-audio-cover-placeholder"
              aria-hidden="true"
            >
              <Music2 size={64} />
            </span>
          )}
        </div>
      )}

      {isYouTubeAudioOnly && (
        <div
          className={styles.videoUnavailable}
          role="status"
          data-testid="overlay-video-unavailable"
        >
          Видео недоступно — играет аудио
        </div>
      )}

      {!isHidden && playbackInfo.isWaitingForCache && (
        <div
          className={styles.cachePending}
          role="status"
          aria-live="polite"
          data-testid="overlay-video-cache-pending"
        >
          <span className={styles.cachePendingText}>
            {playbackInfo.waitingLabel}
          </span>
        </div>
      )}
    </div>
  );
}

/**
 * Видео-слой оверлея.
 *
 * Каждый вариант оформления рисует видео сам, но экземпляр плеера должен
 * оставаться один: смена варианта не должна пересоздавать компонент и
 * перезапускать трек. Поэтому видео вынесено в отдельный компонент.
 *
 * Компонент рендерится только в режиме `Video`; остальные режимы рисуют
 * обложку через `OverlayBackdrop`. Трек из браузера не имеет медиаплеера
 * SoundRequest, поэтому для него слой пустой.
 */
export function OverlayVideo(
  properties: OverlayVideoProperties
): ReactElement | null {
  const { currentTrack, queueItemId, playerState, isMainPlayer, localVolume } =
    useUnifiedPlayerViewModel();

  if (!currentTrack) {
    return null;
  }

  return (
    <OverlayVideoPlayer
      {...properties}
      currentTrack={currentTrack}
      queueItemId={queueItemId}
      playerState={playerState}
      isMainPlayer={isMainPlayer}
      localVolume={localVolume}
    />
  );
}
