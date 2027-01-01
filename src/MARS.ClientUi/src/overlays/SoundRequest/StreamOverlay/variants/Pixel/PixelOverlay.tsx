import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";
import { OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./PixelOverlay.module.scss";

const SEGMENTS = 12;

/**
 * Вариант «Pixel»: 8-битный экран — видео в CRT-бевеле со сканлайнами,
 * пиксельный шрифт и сегментный прогресс-бар.
 */
export function PixelOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  const percent = Math.round(
    Math.min(Math.max(info.progressRatio, 0), 1) * 100
  );
  const filled = Math.round((percent / 100) * SEGMENTS);

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-pixel"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo className={styles.video} isHidden={!info.isVideoMode} />

      {!info.isAudioOnly && (
        <>
          <span className={styles.scanlines} aria-hidden="true" />
          <span className={styles.bezel} aria-hidden="true" />

          <div className={styles.hud}>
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

            <div className={styles.progressRow}>
              {info.hasDuration && (
                <div
                  className={styles.segments}
                  role="progressbar"
                  aria-label="Прогресс трека"
                  aria-valuemin={0}
                  aria-valuemax={100}
                  aria-valuenow={percent}
                  aria-valuetext={
                    info.browserTrack
                      ? info.browserTrack.timeLabel
                      : `${info.elapsedLabel} из ${info.durationLabel}`
                  }
                >
                  {Array.from({ length: SEGMENTS }, (_, index) => (
                    <span
                      key={index}
                      className={
                        index < filled ? styles.segmentOn : styles.segment
                      }
                    />
                  ))}
                </div>
              )}
              <span className={styles.time}>
                {info.browserTrack
                  ? info.browserTrack.timeLabel
                  : `${info.elapsedLabel}/${info.durationLabel}`}
              </span>
            </div>
          </div>
        </>
      )}
    </div>
  );
}
