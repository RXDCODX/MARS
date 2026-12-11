import { Music } from "lucide-react";

import { OverlayBackdrop, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./SplitPanelOverlay.module.scss";

/**
 * Вариант «Split Panel»: видео сверху, панель с треком снизу.
 *
 * Две явные зоны вместо плашки поверх картинки: на кадре 400×400 панель
 * получает крупную обложку и крупный заголовок, а видео остаётся отдельным
 * прямоугольником без наложений.
 */
export function SplitPanelOverlay() {
  const info = useOverlayInfo();

  if (info.isAudioOnly) {
    return null;
  }

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-split-panel"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <div className={styles.stage}>
        {info.isVideoMode ? (
          <OverlayVideo className={styles.video} />
        ) : (
          <OverlayBackdrop artworkUrl={info.artworkUrl} blur={50} />
        )}
      </div>

      <aside className={styles.panel}>
        <span className={styles.cover}>
          {info.artworkUrl ? (
            <img src={info.artworkUrl} alt="" />
          ) : (
            <Music size={30} aria-hidden="true" />
          )}
        </span>

        <div className={styles.info}>
          <span className={styles.title}>{info.title}</span>
          <span className={styles.authors}>{info.authors}</span>
          <span className={styles.requester}>заказал {info.requester}</span>
        </div>

        <span className={styles.time}>
          {info.elapsedLabel} / {info.durationLabel}
        </span>

        <OverlayProgress
          ratio={info.progressRatio}
          thickness={5}
          valueText={`${info.elapsedLabel} из ${info.durationLabel}`}
          className={styles.progress}
        />
      </aside>
    </div>
  );
}
