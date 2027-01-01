import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";
import { OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./PosterOverlay.module.scss";

/**
 * Вариант «Poster»: типографика на цветных плитках поверх видео — жёсткие
 * прямоугольники без размытия и скруглений.
 */
export function PosterOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-poster"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo className={styles.video} isHidden={!info.isVideoMode} />

      {!info.isAudioOnly && (
        <div className={styles.poster}>
          <div className={styles.titleBlock}>
            <span className={styles.title}>{info.title}</span>
          </div>

          <div className={styles.row}>
            <div className={styles.artistBlock}>{info.authors}</div>
            <div className={styles.requesterBlock}>
              {info.isBrowserTrack && info.browserTrack ? (
                <BrowserTrackBadge view={info.browserTrack} />
              ) : (
                <>
                  <span className={styles.requesterLabel}>заказал</span>
                  <RequesterInline
                    requester={info.requester}
                    avatarUrl={info.requesterAvatarUrl}
                    color={info.requesterColor}
                  />
                </>
              )}
            </div>
          </div>

          <div className={styles.progressBlock}>
            {info.hasDuration && (
              <OverlayProgress
                className={styles.progress}
                ratio={info.progressRatio}
                thickness={6}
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
          </div>
        </div>
      )}
    </div>
  );
}
