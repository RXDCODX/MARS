import { Music } from "lucide-react";

import { OverlayIdle, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./SplitPanelOverlay.module.scss";

const COMMANDS = [
  { command: "!sr", description: "добавить трек" },
  { command: "!song", description: "что играет" },
  { command: "!queue", description: "позиция в очереди" },
];

/**
 * Вариант «Split Panel»: видео слева, вертикальная панель справа.
 *
 * Панель занимает треть кадра и живёт как самостоятельная колонка: обложка,
 * трек, заказчик, прогресс и памятка по командам. Подходит, когда видео 4:3 или
 * вертикальное — панель выравнивает кадр.
 */
export function SplitPanelOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-split-panel">
      <div className={styles.stage}>
        {info.isVideoMode ? (
          <OverlayVideo className={styles.video} />
        ) : (
          <div className={styles.audioStub}>
            <Music size={64} aria-hidden="true" />
            <span>Только аудио</span>
          </div>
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
          <span className={styles.label}>Сейчас играет</span>
          <span className={styles.title}>{info.title}</span>
          <span className={styles.authors}>{info.authors}</span>
          <span className={styles.requester}>заказал {info.requester}</span>
        </div>

        <div className={styles.timeline}>
          <OverlayProgress
            ratio={info.progressRatio}
            thickness={5}
            className={styles.progress}
          />
          <span className={styles.time}>
            {info.elapsedLabel} / {info.durationLabel}
          </span>
        </div>

        <ul className={styles.commands}>
          {COMMANDS.map(item => (
            <li key={item.command} className={styles.commandRow}>
              <span className={styles.command}>{item.command}</span>
              <span className={styles.commandHint}>{item.description}</span>
            </li>
          ))}
        </ul>
      </aside>
    </div>
  );
}
