import { Music } from "lucide-react";

import { OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./CornerCardOverlay.module.scss";
import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";

const RING_RADIUS = 26;
const RING_CIRCUMFERENCE = 2 * Math.PI * RING_RADIUS;

/**
 * Вариант «Corner Card»: карточка с обложкой и кольцом прогресса в правом
 * нижнем углу.
 *
 * Кольцо заменяет линейную полосу — композиция держится на крупной обложке, а
 * не на строке прогресса. Карточка прижата к углу кадра 400×400, чтобы не
 * появлялось «поля» вокруг виджета.
 */
export function CornerCardOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-corner-card"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo
        className={info.isVideoMode ? styles.video : undefined}
        isHidden={!info.isVideoMode}
      />

      {!info.isAudioOnly && (
        <div className={styles.card}>
          <div className={styles.art}>
            {info.artworkUrl ? (
              <img src={info.artworkUrl} alt="" />
            ) : (
              <Music size={34} aria-hidden="true" />
            )}

            {info.hasDuration && (
              <svg
                className={styles.ring}
                viewBox="0 0 64 64"
                role="progressbar"
                aria-label="Прогресс трека"
                aria-valuemin={0}
                aria-valuemax={100}
                aria-valuenow={Math.round(info.progressRatio * 100)}
                aria-valuetext={
                  info.browserTrack
                    ? info.browserTrack.timeLabel
                    : `${info.elapsedLabel} из ${info.durationLabel}`
                }
              >
                <circle
                  className={styles.ringTrack}
                  cx="32"
                  cy="32"
                  r={RING_RADIUS}
                />
                <circle
                  className={styles.ringFill}
                  cx="32"
                  cy="32"
                  r={RING_RADIUS}
                  strokeDasharray={RING_CIRCUMFERENCE}
                  strokeDashoffset={
                    RING_CIRCUMFERENCE * (1 - Math.min(info.progressRatio, 1))
                  }
                />
              </svg>
            )}
          </div>

          <div className={styles.body}>
            <span className={styles.title}>{info.title}</span>
            <span className={styles.meta}>{info.authors}</span>
            {info.isBrowserTrack && info.browserTrack ? (
              <span className={styles.requester}>
                <BrowserTrackBadge view={info.browserTrack} />
              </span>
            ) : (
              <span className={styles.requester}>
                заказал{" "}
                <RequesterInline
                  requester={info.requester}
                  avatarUrl={info.requesterAvatarUrl}
                  color={info.requesterColor}
                />
              </span>
            )}
            <span className={styles.time}>
              {info.browserTrack
                ? info.browserTrack.timeLabel
                : info.hasDuration
                  ? `${info.elapsedLabel} / ${info.durationLabel}`
                  : info.elapsedLabel}
            </span>
          </div>
        </div>
      )}
    </div>
  );
}
