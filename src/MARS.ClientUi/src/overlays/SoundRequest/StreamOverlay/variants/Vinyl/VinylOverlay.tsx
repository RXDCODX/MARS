import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";
import { OverlayArtwork, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./VinylOverlay.module.scss";

/**
 * Вариант «Vinyl»: вращающаяся пластинка с обложкой-лейблом и тонармом.
 *
 * Музыкальный вариант: в режиме видео показывает обложку вместо кадра, а
 * плеер остаётся смонтированным и скрытым, чтобы звук не прерывался.
 */
export function VinylOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-vinyl"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo isHidden />

      {!info.isAudioOnly && (
        <div className={styles.stage}>
          <div className={styles.record}>
            <div className={styles.disc}>
              <OverlayArtwork
                artworkUrl={info.artworkUrl}
                className={styles.label}
              />
              <span className={styles.spindle} aria-hidden="true" />
            </div>
            <svg
              className={styles.tonearm}
              viewBox="0 0 120 160"
              aria-hidden="true"
              focusable="false"
            >
              <circle className={styles.pivot} cx="100" cy="20" r="14" />
              <path className={styles.arm} d="M100 20 L56 120" />
              <rect
                className={styles.head}
                x="40"
                y="112"
                width="28"
                height="36"
                rx="6"
                transform="rotate(18 56 120)"
              />
            </svg>
          </div>

          <div className={styles.caption}>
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
            {info.hasDuration && (
              <OverlayProgress
                className={styles.progress}
                ratio={info.progressRatio}
                thickness={5}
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
