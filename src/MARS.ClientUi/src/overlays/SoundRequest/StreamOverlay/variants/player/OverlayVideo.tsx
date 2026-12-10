import type { ReactElement } from "react";
import { useInjectStyles } from "@/shared/hooks/useInjectStyles";

import { PlayerStateVideoStateEnum } from "@/shared/api";

import { useReactCustomPlayer } from "../../components/useReactCustomPlayer";
import { useUnifiedPlayerViewModel } from "../../components/useUnifiedPlayerViewModel";

const TRANSPARENT_BACKGROUND_STYLES = `
  body, #root, html {
    background-color: transparent !important;
    background: transparent !important;
  }
`;

interface OverlayVideoProperties {
  className?: string;
}

/**
 * Видео-слой оверлея.
 *
 * Каждый вариант оформления рисует видео сам, но экземпляр ReactPlayer должен
 * оставаться один: смена варианта пересоздаёт компонент и перезапускает трек.
 * Поэтому видео вынесено в отдельный компонент, а не в общий хук с условным
 * вызовом.
 */
export function OverlayVideo({
  className,
}: OverlayVideoProperties): ReactElement | null {
  const {
    currentTrack,
    queueItemId,
    playerState,
    isMainPlayer,
    hasUserInteracted,
    localVolume,
    videoState,
  } = useUnifiedPlayerViewModel();

  const { playerContainerRef, playerElement } = useReactCustomPlayer({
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

  const isVideoMode = videoState === PlayerStateVideoStateEnum.Video;

  useInjectStyles(
    isVideoMode ? "" : TRANSPARENT_BACKGROUND_STYLES,
    "video-screen-transparent-bg"
  );

  if (!currentTrack) {
    return null;
  }

  return (
    <div
      ref={playerContainerRef}
      className={className}
      data-testid="overlay-video"
    >
      {playerElement}
    </div>
  );
}
