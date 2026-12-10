import { Music } from "lucide-react";

import {
  OverlayBackdrop,
  OverlayIdle,
  OverlayProgress,
  OverlayVideo,
} from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./BlurStageOverlay.module.scss";

/**
 * Вариант «Blur Stage»: видео на весь кадр, подпись снизу лежит на размытой
 * обложке трека.
 *
 * Виджет занимает кадр целиком: видео не сжимается, а размытие живёт под
 * текстом подписи — так кадр не выглядит обрезанным и не оставляет полей.
 */
export function BlurStageOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-blur-stage">
      {info.isVideoMode ? (
        <OverlayVideo className={styles.video} />
      ) : (
        <div className={styles.audioStub}>
          <OverlayBackdrop artworkUrl={info.artworkUrl} blur={54} />
          <Music size={72} aria-hidden="true" />
        </div>
      )}

      <div className={styles.caption}>
        <OverlayBackdrop artworkUrl={info.artworkUrl} blur={38} />

        <span className={styles.cover}>
          {info.artworkUrl ? (
            <img src={info.artworkUrl} alt="" />
          ) : (
            <Music size={18} aria-hidden="true" />
          )}
        </span>

        <span className={styles.body}>
          <span className={styles.title}>{info.title}</span>
          <span className={styles.meta}>
            {info.authors} · заказал {info.requester}
          </span>
        </span>

        <span className={styles.time}>
          {info.elapsedLabel} / {info.durationLabel}
        </span>

        <OverlayProgress
          ratio={info.progressRatio}
          thickness={4}
          className={styles.progress}
        />
      </div>
    </div>
  );
}
