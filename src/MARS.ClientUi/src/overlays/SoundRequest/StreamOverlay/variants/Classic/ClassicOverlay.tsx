import { UnifiedPlayerView } from "../../components";

import styles from "./ClassicOverlay.module.scss";

/**
 * Вариант «Classic»: прежний вид оверлея — видео и плашка `InfoBar` снизу.
 * Оставлен как дефолт, чтобы поведение OBS-источников не менялось само по себе.
 */
export function ClassicOverlay() {
  return (
    <div className={styles.root} data-testid="sr-overlay-classic">
      <UnifiedPlayerView />
    </div>
  );
}
