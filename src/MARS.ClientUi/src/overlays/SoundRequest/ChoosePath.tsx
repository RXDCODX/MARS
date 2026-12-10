import { Check } from "lucide-react";
import { useEffect, useState } from "react";
import { Link, useLocation } from "react-router-dom";

import {
  LAYOUT_ORDER,
  LAYOUT_REGISTRY,
  useSelectedLayout,
} from "./Player/layouts";
import styles from "./ChoosePath.module.scss";
import { TrackList } from "./TrackList/TrackList";
import { VideoScreen } from "./VideoScreen/VideoScreen";

const ChoosePath: React.FC = () => {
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

  // Если путь /sr/player - рендерим VideoScreen
  if (path === "/sr/player") {
    return <VideoScreen />;
  }

  // Если путь /sr/tracklist - рендерим TrackList (Player)
  if (path === "/sr/tracklist") {
    return <TrackList />;
  }

  // Для /sr и любого неизвестного пути — выбор: видеоэкран, пульт и тема пульта
  return (
    <div className={styles["choose-path"]} data-testid="obs-choose-path">
      <Link
        to="/sr/player"
        className={styles.column}
        data-testid="link-video-screen"
      >
        <span className={styles.label}>VideoScreen</span>
      </Link>

      <Link
        to={`/sr/tracklist?layout=${layout}`}
        className={styles.column}
        data-testid="link-tracklist"
      >
        <span className={styles.label}>TRACK LIST</span>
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
          Выбор сохраняется в браузере и открывается на TRACK LIST. Сменить тему
          можно и кнопкой в правом нижнем углу пульта.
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

export default ChoosePath;
export { ChoosePath };
