import type { ReactElement } from "react";

import { isSoundCloudTrack } from "../../components/playerSource";
import { useReactCustomPlayer } from "../../components/useReactCustomPlayer";
import { useUnifiedPlayerViewModel } from "../../components/useUnifiedPlayerViewModel";
import styles from "./OverlayPrimitives.module.scss";

interface OverlayVideoProperties {
  className?: string;
  /** В не-видео режимах плеер остаётся смонтированным, чтобы звук не прерывался. */
  isHidden?: boolean;
}

/**
 * Видео-слой оверлея.
 *
 * Каждый вариант оформления рисует видео сам, но экземпляр ReactPlayer должен
 * оставаться один: смена варианта пересоздаёт компонент и перезапускает трек.
 * Поэтому видео вынесено в отдельный компонент, а не в общий хук с условным
 * вызовом.
 *
 * Компонент рендерится только в режиме `Video`; остальные режимы рисуют
 * обложку через `OverlayBackdrop`.
 */
export function OverlayVideo({
  className,
  isHidden = false,
}: OverlayVideoProperties): ReactElement | null {
  const {
    currentTrack,
    queueItemId,
    playerState,
    isMainPlayer,
    hasUserInteracted,
    localVolume,
  } = useUnifiedPlayerViewModel();

  const { playerContainerRef, playerElement, playbackInfo } =
    useReactCustomPlayer({
      track: currentTrack,
      queueItemId,
      playerState,
      isMainPlayer,
      hasUserInteracted,
      localVolume,
      pauseSuppressionMs: 900,
      // В OBS никто не нажимает кнопки в кадре, а родная панель YouTube на
      // карточке 400 px съедает четверть виджета: заголовок ролика, канал,
      // «Другие видео». Управление остаётся на пульте.
      playerView: { width: "100%", height: "100%", controls: false },
    });

  if (!currentTrack) {
    return null;
  }

  const showsSoundCloudCover = !isHidden && isSoundCloudTrack(currentTrack);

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
      <div className={showsSoundCloudCover ? styles.hiddenPlayer : undefined}>
        {playerElement}
      </div>

      {showsSoundCloudCover && currentTrack.artworkUrl && (
        <div
          className={styles.soundCloudCover}
          data-testid="overlay-soundcloud-cover"
        >
          <img
            src={currentTrack.artworkUrl}
            alt=""
            className={styles.soundCloudCoverImage}
          />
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
