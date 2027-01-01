import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";
import { OverlayArtwork, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./PolaroidOverlay.module.scss";

/**
 * Вариант «Polaroid»: фото в белой рамке с рукописной подписью и скотчем.
 * Музыкальный вариант: вместо видео показывает обложку.
 */
export function PolaroidOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-polaroid"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo isHidden />

      {!info.isAudioOnly && (
        <figure className={styles.frame}>
          <span className={styles.tape} aria-hidden="true" />
          <OverlayArtwork
            artworkUrl={info.artworkUrl}
            className={styles.photo}
          />
          <figcaption className={styles.caption}>
            <span className={styles.title}>{info.title}</span>
            <span className={styles.artist}>{info.authors}</span>
            <span className={styles.requester}>
              {info.isBrowserTrack && info.browserTrack ? (
                <BrowserTrackBadge view={info.browserTrack} />
              ) : (
                <>
                  заказал{" "}
                  <RequesterInline
                    requester={info.requester}
                    avatarUrl={info.requesterAvatarUrl}
                    color={info.requesterColor}
                  />
                </>
              )}
            </span>
            <span className={styles.progressRow}>
              {info.hasDuration && (
                <OverlayProgress
                  className={styles.progress}
                  ratio={info.progressRatio}
                  thickness={4}
                  valueText={
                    info.browserTrack
                      ? info.browserTrack.timeLabel
                      : `${info.elapsedLabel} из ${info.durationLabel}`
                  }
                />
              )}
              <span className={styles.time}>
                {info.browserTrack
                  ? info.browserTrack.timeLabel
                  : `${info.elapsedLabel} / ${info.durationLabel}`}
              </span>
            </span>
          </figcaption>
        </figure>
      )}
    </div>
  );
}
