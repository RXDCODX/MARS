import { Music } from "lucide-react";

import { OverlayIdle, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./CornerCardOverlay.module.scss";

const RING_RADIUS = 26;
const RING_CIRCUMFERENCE = 2 * Math.PI * RING_RADIUS;

/**
 * Вариант «Corner Card»: компактная карточка в правом нижнем углу с обложкой и
 * кольцом прогресса. Видео занимает весь кадр, карточка не мешает субтитрам и
 * чату, которые обычно стоят в других углах.
 */
export function CornerCardOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-corner-card">
      {info.isVideoMode && <OverlayVideo className={styles.video} />}

      <div className={styles.card}>
        <div className={styles.art}>
          {info.artworkUrl ? (
            <img src={info.artworkUrl} alt="" />
          ) : (
            <Music size={26} aria-hidden="true" />
          )}

          <svg
            className={styles.ring}
            viewBox="0 0 64 64"
            role="progressbar"
            aria-label="Прогресс трека"
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={Math.round(info.progressRatio * 100)}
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
        </div>

        <div className={styles.body}>
          <span className={styles.label}>Сейчас играет</span>
          <span className={styles.title}>{info.title}</span>
          <span className={styles.meta}>{info.authors}</span>
          <span className={styles.requester}>заказал {info.requester}</span>
          <span className={styles.time}>
            {info.elapsedLabel} / {info.durationLabel}
          </span>
        </div>
      </div>
    </div>
  );
}
