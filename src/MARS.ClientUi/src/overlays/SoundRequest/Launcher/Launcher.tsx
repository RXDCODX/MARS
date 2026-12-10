import { Check } from "lucide-react";
import { useEffect, useState } from "react";
import { Link, useLocation } from "react-router-dom";

import {
  LAYOUT_ORDER,
  LAYOUT_REGISTRY,
  useSelectedLayout,
} from "../Player/layouts";
import styles from "./Launcher.module.scss";
import { StreamerConsole } from "../Console/StreamerConsole";
import { StreamOverlay } from "../StreamOverlay/StreamOverlay";

const SoundRequestLauncher: React.FC = () => {
  const location = useLocation();
  const [isInitialized, setIsInitialized] = useState(false);
  const { layout, setLayout } = useSelectedLayout();

  useEffect(() => {
    setIsInitialized(true);
  }, []);

  if (!isInitialized) {
    return null;
  }

  const path = location.pathname;

  // Если путь /sr/player - рендерим StreamOverlay
  if (path === "/sr/player") {
    return <StreamOverlay />;
  }

  // Если путь /sr/tracklist - рендерим StreamerConsole (Player)
  if (path === "/sr/tracklist") {
    return <StreamerConsole />;
  }

  // Для /sr и любого неизвестного пути — выбор: оверлей эфира, пульт и тема пульта
  return (
    <div className={styles["choose-path"]} data-testid="obs-choose-path">
      <Link
        to="/sr/player"
        className={styles.column}
        data-testid="link-video-screen"
      >
        <span className={styles.labelGroup}>
          <span className={styles.label}>Оверлей в OBS</span>
          <span className={styles.labelHint}>
            то, что видит зритель: видео и плашка с треком
          </span>
        </span>
      </Link>

      <Link
        to={`/sr/tracklist?layout=${layout}`}
        className={styles.column}
        data-testid="link-tracklist"
      >
        <span className={styles.labelGroup}>
          <span className={styles.label}>Пульт стримера</span>
          <span className={styles.labelHint}>
            очередь, управление и настройки
          </span>
        </span>
      </Link>

      <section
        className={styles.themeColumn}
        aria-labelledby="sr-theme-title"
        data-testid="choose-theme"
      >
        <h1 className={styles.themeTitle} id="sr-theme-title">
          Тема пульта
        </h1>
        <p className={styles.themeHint}>
          Выбор сохраняется в браузере и открывается на пульте стримера. Сменить
          тему можно и кнопкой в правом нижнем углу пульта.
        </p>

        <ul className={styles.themeList}>
          {LAYOUT_ORDER.map(layoutId => {
            const definition = LAYOUT_REGISTRY[layoutId];
            const isActive = layoutId === layout;

            return (
              <li key={layoutId}>
                <button
                  type="button"
                  className={`${styles.themeOption} ${
                    isActive ? styles.themeOptionActive : ""
                  }`}
                  onClick={() => setLayout(layoutId)}
                  aria-pressed={isActive}
                  data-testid={`choose-theme-${layoutId}`}
                >
                  <span
                    className={styles.themeSwatch}
                    style={{ background: definition.accent }}
                    aria-hidden="true"
                  />
                  <span className={styles.themeText}>
                    <span className={styles.themeLabel}>
                      {definition.label}
                    </span>
                    <span className={styles.themeOptionHint}>
                      {definition.hint}
                    </span>
                  </span>
                  {isActive ? (
                    <Check
                      size={15}
                      className={styles.themeCheck}
                      aria-hidden="true"
                    />
                  ) : null}
                </button>
              </li>
            );
          })}
        </ul>

        <p className={styles.themeSelected} aria-live="polite">
          Активная тема: {LAYOUT_REGISTRY[layout].label}
        </p>
      </section>
    </div>
  );
};

export default SoundRequestLauncher;
export { SoundRequestLauncher };
