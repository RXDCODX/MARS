import { memo } from "react";
import { useShallow } from "zustand/react/shallow";

import { PlayerStateStateEnum } from "@/shared/api";

import { BrowserTrackBadge, useBrowserTrackViewModel } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";
import { TrackPlatformBadge } from "../../components/TrackPlatformBadge";
import { useQueueWaitLabels } from "../../hooks";
import { usePlayerStore } from "../../stores/usePlayerStore";
import { formatDuration, getAuthorsString } from "../../utils";
import styles from "./CurrentTrack.module.scss";

/**
 * Компонент отображения текущего трека
 * Показывает информацию о треке и исполнителе
 */
function CurrentTrackComponent() {
  const { currentQueueItem, browserTrackSource, isPlaying } = usePlayerStore(
    useShallow(state => ({
      currentQueueItem: state.playerState?.currentQueueItem,
      browserTrackSource: state.playerState?.browserTrack ?? null,
      isPlaying: state.playerState?.state === PlayerStateStateEnum.Playing,
    }))
  );

  const waitFor = useQueueWaitLabels();
  const track = currentQueueItem?.track;
  const browserTrack = useBrowserTrackViewModel(
    browserTrackSource && !currentQueueItem ? browserTrackSource : null
  );

  if (!track && browserTrack) {
    return (
      <div className={styles.container}>
        <h5 className={styles.title}>Сейчас играет</h5>
        <div className={`${styles.trackCard} ${styles.playing}`}>
          {browserTrack.artworkUrl && (
            <div className={styles.artwork}>
              <img src={browserTrack.artworkUrl} alt={browserTrack.title} />
              <div className={styles.playingOverlay}>
                <div className={styles.equalizer}>
                  <span className={styles.bar}></span>
                  <span className={styles.bar}></span>
                  <span className={styles.bar}></span>
                </div>
              </div>
            </div>
          )}
          <div className={styles.trackInfo}>
            <h6 className={styles.trackName}>{browserTrack.title}</h6>
            <p className={styles.trackAuthor}>{browserTrack.subtitle}</p>
            <BrowserTrackBadge
              view={browserTrack}
              className={styles.platformBadge}
            />
            <div className={styles.browserTime}>{browserTrack.timeLabel}</div>
            <div
              className={styles.browserProgress}
              role="progressbar"
              aria-label="Прогресс трека"
              aria-valuemin={0}
              aria-valuemax={100}
              aria-valuenow={Math.round(browserTrack.progressRatio * 100)}
              aria-valuetext={
                browserTrack.hasDuration
                  ? `${browserTrack.elapsedLabel} из ${browserTrack.durationLabel}`
                  : browserTrack.elapsedLabel
              }
            >
              <span
                className={styles.browserProgressFill}
                style={{
                  width: browserTrack.hasDuration
                    ? `${Math.round(browserTrack.progressRatio * 100)}%`
                    : 0,
                }}
              />
            </div>
          </div>
        </div>
      </div>
    );
  }

  if (!track) {
    return (
      <div className={styles.container}>
        <h5 className={styles.title}>Сейчас играет</h5>
        <p className={styles.noTrack}>Нет активного трека</p>
      </div>
    );
  }

  return (
    <div className={styles.container}>
      <h5 className={styles.title}>Сейчас играет</h5>
      <div className={`${styles.trackCard} ${isPlaying ? styles.playing : ""}`}>
        {track.artworkUrl && (
          <div className={styles.artwork}>
            <img src={track.artworkUrl} alt={track.trackName} />
            {isPlaying && (
              <div className={styles.playingOverlay}>
                <div className={styles.equalizer}>
                  <span className={styles.bar}></span>
                  <span className={styles.bar}></span>
                  <span className={styles.bar}></span>
                </div>
              </div>
            )}
          </div>
        )}
        <div className={styles.trackInfo}>
          <h6 className={styles.trackName}>{track.trackName}</h6>
          <p className={styles.trackAuthor}>
            {getAuthorsString(track.authors)}
          </p>
          <TrackPlatformBadge track={track} className={styles.platformBadge} />
          {currentQueueItem.requestedByTwitchId && (
            <p className={styles.requestedBy}>
              <RequesterInline
                displayName={currentQueueItem.requestedByDisplayName}
                twitchId={currentQueueItem.requestedByTwitchId}
                waitLabel={waitFor(currentQueueItem)}
                avatarSize="1.2em"
              />
            </p>
          )}
          <div className={styles.duration}>
            {formatDuration(track.duration || "PT0S")}
          </div>
        </div>
      </div>
    </div>
  );
}

export const CurrentTrack = memo(CurrentTrackComponent);
