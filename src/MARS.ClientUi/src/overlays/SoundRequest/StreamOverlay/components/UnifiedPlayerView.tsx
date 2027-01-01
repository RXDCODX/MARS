import { Music2 } from "lucide-react";

import type { BrowserTrackInfo } from "@/shared/api";
import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";
import { useInjectStyles } from "@/shared/hooks/useInjectStyles";

import { useBrowserTrackViewModel } from "../../shared";
import { CommandCarousel } from "./CommandCarousel";
import { InfoBar } from "./InfoBar";
import { isAudioOnlyVideoTrack, isExternalAudioTrack } from "./playerSource";
import {
  PrimaryPlayerContext,
  useIsPrimaryPlayer,
} from "./PrimaryPlayerContext";
import { useStreamOverlayStore } from "../store/useStreamOverlayStore";
import styles from "./UnifiedPlayerView.module.scss";
import { useStreamMediaPlayer } from "./useStreamMediaPlayer";
import { useUnifiedPlayerViewModel } from "./useUnifiedPlayerViewModel";

const TRANSPARENT_BACKGROUND_STYLES = `
  body {
    background-color: transparent !important;
    background: transparent !important;
  }

  #root {
    background-color: transparent !important;
    background: transparent !important;
  }

  html {
    background-color: transparent !important;
    background: transparent !important;
  }
`;

/**
 * Единый компонент плеера для всех режимов (Video, NoVideo, AudioOnly).
 * Один постоянный media-элемент остаётся в DOM и скрывается только стилями,
 * поэтому переключение режимов и пауза не перезагружают трек.
 */
function SoundRequestPlayerViewComponent() {
  const {
    currentTrack: viewTrack,
    queueItemId,
    playerState,
    isMainPlayer,
    localVolume,
    videoState,
  } = useUnifiedPlayerViewModel();
  const currentTrack = viewTrack!;

  const { playerContainerRef, playbackInfo } = useStreamMediaPlayer({
    track: currentTrack,
    queueItemId,
    playerState,
    isMainPlayer,
    localVolume,
    playerView: {
      width: "100%",
      height: "100%",
      objectFit: "fill",
    },
  });

  const isVideoMode = videoState === PlayerStateVideoStateEnum.Video;
  const isNoVideoMode = videoState === PlayerStateVideoStateEnum.NoVideo;
  const isAudioOnlyMode = videoState === PlayerStateVideoStateEnum.AudioOnly;
  const isNeedsTransparentBackground = !isVideoMode;
  const isNotPlaying =
    playerState?.state != undefined &&
    playerState.state !== PlayerStateStateEnum.Playing;

  const showCachePending = playbackInfo.isWaitingForCache && !isAudioOnlyMode;
  const isYouTubeAudioOnly = isAudioOnlyVideoTrack(currentTrack);
  const showsAudioCover =
    isVideoMode &&
    (isExternalAudioTrack(currentTrack) || isYouTubeAudioOnly) &&
    Boolean(currentTrack.artworkUrl);
  const showsAudioPlaceholder =
    isVideoMode && isYouTubeAudioOnly && !currentTrack.artworkUrl;
  const showsVideoUnavailable = isVideoMode && isYouTubeAudioOnly;

  // In video mode, show command carousel in the player area when paused/stopped
  const showCommandsInVideoArea = isVideoMode && isNotPlaying && currentTrack;

  useInjectStyles(
    isNeedsTransparentBackground ? TRANSPARENT_BACKGROUND_STYLES : "",
    "video-screen-transparent-bg"
  );

  const playerClassName =
    isVideoMode && !showsAudioCover && !showsAudioPlaceholder
      ? styles.videoPlayer
      : styles.hiddenPlayer;
  const containerClassName = isVideoMode
    ? styles.videoContainer
    : isNoVideoMode
      ? styles.noVideoContainer
      : styles.audioOnlyContainer;
  const showInfoBar = isMainPlayer && (isVideoMode || isNoVideoMode);

  return (
    <div className={containerClassName}>
      <div className={styles.mediaStage}>
        {(showsAudioCover || showsAudioPlaceholder) && (
          <div className={styles.audioCover} data-testid="player-audio-cover">
            {currentTrack.artworkUrl ? (
              <img
                src={currentTrack.artworkUrl}
                alt=""
                className={styles.audioCoverImage}
              />
            ) : (
              <span
                className={styles.audioCoverPlaceholder}
                data-testid="player-audio-cover-placeholder"
                aria-hidden="true"
              >
                <Music2 size={64} />
              </span>
            )}
          </div>
        )}

        {showsVideoUnavailable && (
          <div
            className={styles.videoUnavailable}
            role="status"
            data-testid="player-video-unavailable"
          >
            Видео недоступно — играет аудио
          </div>
        )}

        <div
          className={
            showCommandsInVideoArea ? styles.hiddenPlayer : playerClassName
          }
          ref={playerContainerRef}
        />

        {showCachePending && (
          <div
            className={styles.cachePending}
            role="status"
            aria-live="polite"
            data-testid="player-cache-pending"
          >
            <span className={styles.cachePendingLabel}>
              {playbackInfo.waitingLabel}
            </span>
          </div>
        )}

        {showCommandsInVideoArea && (
          <div className={styles.videoPlayer}>
            <CommandCarousel />
          </div>
        )}
      </div>

      {showInfoBar && (
        <div className={isNoVideoMode ? styles.infoBarBottom : undefined}>
          <InfoBar />
        </div>
      )}
    </div>
  );
}

function BrowserTrackPlayerView({
  browserTrack,
  isMainPlayer,
}: {
  browserTrack: BrowserTrackInfo;
  isMainPlayer: boolean;
}) {
  const view = useBrowserTrackViewModel(browserTrack);

  useInjectStyles(TRANSPARENT_BACKGROUND_STYLES, "video-screen-transparent-bg");

  if (!view) {
    return null;
  }

  return (
    <div className={styles.videoContainer} data-testid="player-browser-track">
      <div className={styles.mediaStage}>
        <div className={styles.audioCover} data-testid="player-browser-cover">
          {view.artworkUrl ? (
            <img
              src={view.artworkUrl}
              alt=""
              className={styles.audioCoverImage}
            />
          ) : (
            <span className={styles.audioCoverPlaceholder} aria-hidden="true">
              <Music2 size={64} />
            </span>
          )}
        </div>
      </div>

      {isMainPlayer && <InfoBar />}
    </div>
  );
}

function UnifiedPlayerViewComponent() {
  const isMainPlayer = useIsPrimaryPlayer();
  const currentTrack = useStreamOverlayStore(
    state => state.playerState?.currentQueueItem?.track ?? null
  );
  const browserTrack = useStreamOverlayStore(
    state => state.playerState?.browserTrack ?? null
  );

  if (!currentTrack && browserTrack) {
    return (
      <PrimaryPlayerContext.Provider value={isMainPlayer}>
        <BrowserTrackPlayerView
          browserTrack={browserTrack}
          isMainPlayer={isMainPlayer}
        />
      </PrimaryPlayerContext.Provider>
    );
  }

  if (!currentTrack) {
    return null;
  }

  return <SoundRequestPlayerViewComponent />;
}

export const UnifiedPlayerView = UnifiedPlayerViewComponent;
