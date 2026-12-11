import { Suspense } from "react";

import { OVERLAY_REGISTRY } from "./registry";
import styles from "./StreamOverlayHost.module.scss";
import { useSelectedOverlay } from "./useSelectedOverlay";

/**
 * Хост вариантов оверлея.
 *
 * Инициализация стора и SignalR остаётся в `StreamOverlay`, поэтому смена
 * оформления не пересоздаёт подписку. Сам плеер пересоздаётся: вариант — это
 * другая разметка вокруг видео.
 *
 * Переключателя в кадре нет: тема оверлея выбирается на `/sr`, а источник OBS
 * не должен показывать кнопки или попадать ими в захват.
 */
export function StreamOverlayHost() {
  const { variant } = useSelectedOverlay();
  const ActiveVariant = OVERLAY_REGISTRY[variant].component;

  return (
    <div className={styles.root} data-overlay-variant={variant}>
      <Suspense fallback={<div className={styles.fallback} />}>
        <ActiveVariant />
      </Suspense>
    </div>
  );
}
